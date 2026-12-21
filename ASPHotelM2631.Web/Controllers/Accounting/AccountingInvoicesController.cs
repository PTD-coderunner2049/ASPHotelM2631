using System.Data;
using ASPHotelM2631.Domain.Entities;
using ASPHotelM2631.Domain.Constants;
using ASPHotelM2631.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ASPHotelM2631.Web.Controllers.Accounting;

[ApiController]
[Authorize(Roles = $"{RoleNames.Accountant},{RoleNames.Admin}")]
[Route("api/accounting")]
// FR73/FR75: các route chỉ cho Accountant/Admin. Controller đọc/ghi trực tiếp
// AppDbContext; AccountingControllerBase gom phép tính tiền và ghi AuditLog dùng chung.
public sealed class AccountingInvoicesController(AppDbContext db) : AccountingControllerBase(db)
{
    // GET /api/accounting/invoices: đọc tối đa 100 Invoice mới nhất cùng Booking/Guest.
    // AsNoTracking dùng cho màn tra cứu; dữ liệu được rút gọn trước khi trả về FE.
    [HttpGet("invoices")]
    public async Task<IActionResult> Invoices()
    {
        // Trang kế toán chỉ lấy 100 hóa đơn mới nhất; dữ liệu trả về là DTO gọn cho bảng danh sách.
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

    // GET /api/accounting/bookings/{code}/bill: xem bill kể cả khi chưa lập Invoice.
    // Đọc Booking, ServiceUsages và Payments; bỏ dịch vụ đã hủy khi tính tổng,
    // trừ Refund thành công khỏi số đã thu, rồi tính số dư còn phải thanh toán.
    [HttpGet("bookings/{code}/bill")]
    public async Task<IActionResult> Bill(string code)
    {
        // Bill là màn xem trước: nếu chưa có Invoice, lấy Booking.TotalAmount
        // cộng các ServiceUsage chưa hủy. Nếu đã có Invoice, dùng số trên Invoice
        // vì kế toán có thể đã điều chỉnh RoomAmount.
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
        // Payment thành công mới tính là đã thu; Refund thành công làm giảm số thu.
        // ServiceUsage.UnitPrice là giá chụp lúc khách dùng, không lấy giá danh mục mới.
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

    // POST /api/accounting/bookings/{code}/invoice: chỉ lập cho CheckedIn/CheckedOut.
    // Khóa Booking trong transaction, chặn hóa đơn thứ hai, tính tiền phòng/dịch vụ,
    // lưu Invoice và AuditLog rồi mới commit. Có sẵn tiền thu thì xác định Paid/Issued.
    [HttpPost("bookings/{code}/invoice")]
    public async Task<IActionResult> Issue(string code)
    {
        // F731: transaction + khóa Booking bảo đảm hai request không lập hai Invoice.
        // Chỉ CheckedIn/CheckedOut được phát hành; tính tiền dịch vụ và đã thu
        // dưới cùng khóa rồi lưu Invoice/AuditLog trước khi commit.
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

    // PUT /api/accounting/invoices/{id}/adjust: sửa RoomAmount, giữ ServiceAmount.
    // Không cho tổng mới thấp hơn số đã thu hoặc sửa hóa đơn Void; sau khi lưu,
    // AuditLog ghi giá trị cũ/mới và lý do để truy vết điều chỉnh.
    [HttpPut("invoices/{id:int}/adjust")]
    public async Task<IActionResult> Adjust(int id, AdjustmentRequest request)
    {
        // F752: chỉ RoomAmount được chỉnh thủ công, ServiceAmount do Usage quyết định.
        // Reason bắt buộc; tổng mới phải >= PaidAsync để không tạo số dư âm.
        // Hóa đơn Void không sửa được; mọi thay đổi có bản ghi AuditLog.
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
