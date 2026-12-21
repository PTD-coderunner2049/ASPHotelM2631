using System.Data;
using ASPHotelM2631.Domain.Entities;
using ASPHotelM2631.Domain.Constants;
using ASPHotelM2631.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ASPHotelM2631.Web.Controllers.Accounting;

[ApiController]
[Authorize(Roles = $"{RoleNames.Receptionist},{RoleNames.Admin}")]
[Route("api/accounting")]
public sealed class AccountingInvoicesController(AppDbContext db) : AccountingControllerBase(db)
{
    [HttpGet("invoices")]
    public async Task<IActionResult> Invoices()
    {
        var invoices = await db.Invoices.AsNoTracking()
            .Include(item => item.Booking).ThenInclude(booking => booking.Guest)
            .OrderByDescending(item => item.IssuedAt)
            .Take(100)
            .ToListAsync();
        return Ok(invoices.Select(item => new
        {
            item.InvoiceId,
            item.Booking.Code,
            Guest = item.Booking.Guest.FullName,
            item.RoomAmount,
            item.ServiceAmount,
            item.TotalAmount,
            Status = item.Status.ToString(),
            item.IssuedAt
        }));
    }

    [HttpGet("bookings/{code}/bill")]
    public async Task<IActionResult> Bill(string code)
    {
        var booking = await db.Bookings.AsNoTracking()
            .Include(item => item.Guest)
            .FirstOrDefaultAsync(item => item.Code == code.Trim().ToUpper());
        if (booking is null) return NotFound(new { message = "Không tìm thấy booking." });

        var invoice = await db.Invoices.AsNoTracking()
            .FirstOrDefaultAsync(item => item.BookingId == booking.Id);
        var services = await db.ServiceUsages.AsNoTracking()
            .Where(item => item.BookingId == booking.Id)
            .Select(item => new
            {
                item.ServiceUsageId,
                item.ServiceId,
                item.Service.Name,
                item.Quantity,
                item.UnitPrice,
                item.IsVoided
            }).ToListAsync();
        var payments = await db.Payments.AsNoTracking()
            .Where(item => item.BookingId == booking.Id)
            .OrderByDescending(item => item.CreatedAt)
            .Select(item => new
            {
                item.PaymentId, item.Type, item.Method, item.Status,
                item.Amount, item.TxnRef, item.GatewayRef, item.CreatedAt, item.PaidAt
            }).ToListAsync();
        var paid = payments.Where(item => item.Status == "Succeeded")
            .Sum(item => item.Type == "Refund" ? -item.Amount : item.Amount);
        var serviceTotal = services.Where(item => !item.IsVoided)
            .Sum(item => item.Quantity * item.UnitPrice);
        var total = invoice?.TotalAmount ?? booking.TotalAmount + serviceTotal;
        return Ok(new
        {
            booking.Code,
            Guest = booking.Guest.FullName,
            BookingStatus = booking.Status.ToString(),
            InvoiceId = invoice?.InvoiceId,
            InvoiceStatus = invoice?.Status.ToString(),
            IssuedAt = invoice?.IssuedAt,
            RoomAmount = invoice?.RoomAmount ?? booking.TotalAmount,
            ServiceAmount = invoice?.ServiceAmount ?? serviceTotal,
            TotalAmount = total,
            PaidAmount = paid,
            Balance = Math.Max(total - paid, 0),
            Services = services,
            Payments = payments
        });
    }

    [HttpPost("bookings/{code}/invoice")]
    public async Task<IActionResult> Issue(string code)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
        var booking = await FindBookingAsync(code);
        if (booking is null) return NotFound(new { message = "Không tìm thấy booking." });
        await LockBookingAsync(booking.Id);
        await db.Entry(booking).ReloadAsync();
        if (booking.Status is not (BookingStatus.CheckedIn or BookingStatus.CheckedOut))
            return Conflict(new { message = "Chỉ lập hóa đơn cho booking đã check-in." });
        if (await db.Invoices.AnyAsync(item => item.BookingId == booking.Id))
            return Conflict(new { message = "Booking đã có hóa đơn." });

        var serviceAmount = await ServiceTotalAsync(booking.Id);
        var paid = await PaidAsync(booking.Id);
        var invoice = new Invoice
        {
            BookingId = booking.Id,
            RoomAmount = booking.TotalAmount,
            ServiceAmount = serviceAmount,
            TotalAmount = booking.TotalAmount + serviceAmount,
            Status = paid >= booking.TotalAmount + serviceAmount ? InvoiceStatus.Paid : InvoiceStatus.Issued
        };
        db.Invoices.Add(invoice);
        await db.SaveChangesAsync();
        await AuditAsync("Invoice.Issue", "Invoice", invoice.InvoiceId.ToString(), null,
            new { invoice.RoomAmount, invoice.ServiceAmount, invoice.TotalAmount });
        await transaction.CommitAsync();
        return Ok(new { invoice.InvoiceId, booking.Code, invoice.TotalAmount, Status = invoice.Status.ToString() });
    }

    [HttpPut("invoices/{id:int}/adjust")]
    public async Task<IActionResult> Adjust(int id, AdjustmentRequest request)
    {
        if (request.RoomAmount < 0 || string.IsNullOrWhiteSpace(request.Reason))
            return BadRequest(new { message = "Số tiền phòng phải không âm và cần nêu lý do điều chỉnh." });
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
        var invoice = await db.Invoices.FirstOrDefaultAsync(item => item.InvoiceId == id);
        if (invoice is null) return NotFound(new { message = "Không tìm thấy hóa đơn." });
        await LockBookingAsync(invoice.BookingId);
        await db.Entry(invoice).ReloadAsync();
        if (invoice.Status == InvoiceStatus.Void)
            return Conflict(new { message = "Hóa đơn đã hủy." });

        var paid = await PaidAsync(invoice.BookingId);
        var total = request.RoomAmount + invoice.ServiceAmount;
        if (total < paid)
            return Conflict(new { message = "Tổng hóa đơn không thể thấp hơn số đã thanh toán." });
        var old = new { invoice.RoomAmount, invoice.TotalAmount };
        invoice.RoomAmount = request.RoomAmount;
        invoice.TotalAmount = total;
        invoice.Status = paid >= total ? InvoiceStatus.Paid : InvoiceStatus.Issued;
        await db.SaveChangesAsync();
        await AuditAsync("Invoice.Adjust", "Invoice", id.ToString(), old,
            new { invoice.RoomAmount, invoice.TotalAmount, Reason = request.Reason.Trim() });
        await transaction.CommitAsync();
        return Ok(new { invoice.InvoiceId, invoice.TotalAmount, Status = invoice.Status.ToString() });
    }
}
