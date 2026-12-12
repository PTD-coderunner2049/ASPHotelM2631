using System.Data;
using System.Security.Claims;
using System.Text.Json;
using ASPHotelM2631.Domain.Constants;
using ASPHotelM2631.Domain.Entities;
using ASPHotelM2631.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PaymentIntentService = Stripe.PaymentIntentService;
using StripeClient = Stripe.StripeClient;
using StripeException = Stripe.StripeException;

namespace ASPHotelM2631.Web.Controllers.Accounting;

[ApiController]
[Authorize(Roles = $"{RoleNames.Accountant},{RoleNames.Admin}")]
[Route("api/accounting")]
public sealed class AccountingController(AppDbContext db, IConfiguration configuration) : ControllerBase
{
    public record AdjustmentRequest(decimal RoomAmount, string Reason);
    public record UsageRequest(int ServiceId, int Quantity);
    public record ManualPaymentRequest(decimal Amount, string Method, Guid Reference);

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

    [HttpPost("bookings/{code}/services")]
    public async Task<IActionResult> AddService(string code, UsageRequest request)
    {
        if (request.Quantity < 1 || request.Quantity > 100)
            return BadRequest(new { message = "Số lượng dịch vụ phải từ 1 đến 100." });
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
        var booking = await FindBookingAsync(code);
        if (booking is null) return NotFound(new { message = "Không tìm thấy booking." });
        await LockBookingAsync(booking.Id);
        await db.Entry(booking).ReloadAsync();
        if (booking.Status != BookingStatus.CheckedIn)
            return Conflict(new { message = "Chỉ ghi dịch vụ khi khách đang lưu trú." });
        var service = await db.Services.FindAsync(request.ServiceId);
        if (service is null || !service.IsActive)
            return NotFound(new { message = "Không tìm thấy dịch vụ đang hoạt động." });
        var usage = new ServiceUsage
        {
            BookingId = booking.Id,
            ServiceId = service.ServiceId,
            Quantity = request.Quantity,
            UnitPrice = service.UnitPrice
        };
        db.ServiceUsages.Add(usage);
        await db.SaveChangesAsync();
        await RefreshInvoiceAsync(booking.Id);
        await AuditAsync("ServiceUsage.Add", "ServiceUsage", usage.ServiceUsageId.ToString(), null,
            new { usage.ServiceId, usage.Quantity, usage.UnitPrice });
        await transaction.CommitAsync();
        return Ok(new { usage.ServiceUsageId, usage.Quantity, usage.UnitPrice });
    }

    [HttpDelete("services/{id:int}")]
    public async Task<IActionResult> VoidService(int id)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
        var usage = await db.ServiceUsages
            .Include(item => item.Booking)
            .FirstOrDefaultAsync(item => item.ServiceUsageId == id);
        if (usage is null) return NotFound(new { message = "Không tìm thấy dịch vụ đã dùng." });
        await LockBookingAsync(usage.BookingId);
        await db.Entry(usage.Booking).ReloadAsync();
        await db.Entry(usage).ReloadAsync();
        if (usage.IsVoided) return Conflict(new { message = "Dịch vụ đã được hủy." });
        if (usage.Booking.Status != BookingStatus.CheckedIn)
            return Conflict(new { message = "Chỉ điều chỉnh dịch vụ trước khi check-out." });
        var invoice = await db.Invoices.AsNoTracking()
            .FirstOrDefaultAsync(item => item.BookingId == usage.BookingId);
        if (invoice is not null)
        {
            var newTotal = invoice.TotalAmount - usage.Quantity * usage.UnitPrice;
            if (newTotal < await PaidAsync(usage.BookingId))
                return Conflict(new { message = "Hủy dịch vụ sẽ làm hóa đơn thấp hơn số đã thanh toán." });
        }
        var old = new { usage.IsVoided };
        usage.IsVoided = true;
        await db.SaveChangesAsync();
        await RefreshInvoiceAsync(usage.BookingId);
        await AuditAsync("ServiceUsage.Void", "ServiceUsage", id.ToString(), old,
            new { usage.IsVoided });
        await transaction.CommitAsync();
        return NoContent();
    }

    [HttpPost("bookings/{code}/payments")]
    public async Task<IActionResult> RecordPayment(string code, ManualPaymentRequest request)
    {
        if (request.Amount <= 0 || request.Method is not ("Cash" or "Transfer")
            || request.Reference == Guid.Empty)
            return BadRequest(new { message = "Cần phương thức, số tiền dương và mã giao dịch hợp lệ." });
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
        var booking = await FindBookingAsync(code);
        if (booking is null) return NotFound(new { message = "Không tìm thấy booking." });
        await LockBookingAsync(booking.Id);
        var transactionRef = $"MAN-{request.Reference:N}";
        if (await db.Payments.AnyAsync(item => item.TxnRef == transactionRef))
            return Conflict(new { message = "Giao dịch này đã được ghi nhận." });
        var invoice = await db.Invoices.FirstOrDefaultAsync(item => item.BookingId == booking.Id);
        if (invoice is null || invoice.Status == InvoiceStatus.Void)
            return Conflict(new { message = "Cần lập hóa đơn trước khi ghi nhận thanh toán." });
        var paid = await PaidAsync(booking.Id);
        if (request.Amount > invoice.TotalAmount - paid)
            return Conflict(new { message = "Số tiền vượt quá số còn phải thu." });

        var payment = new Payment
        {
            BookingId = booking.Id,
            Type = "Payment",
            Method = request.Method,
            Status = "Succeeded",
            Amount = request.Amount,
            TxnRef = transactionRef,
            CreatedAt = DateTime.UtcNow,
            PaidAt = DateTime.UtcNow
        };
        db.Payments.Add(payment);
        if (paid + request.Amount >= invoice.TotalAmount) invoice.Status = InvoiceStatus.Paid;
        await db.SaveChangesAsync();
        await AuditAsync("Payment.Record", "Payment", payment.PaymentId.ToString(), null,
            new { payment.Amount, payment.Method, payment.TxnRef });
        await transaction.CommitAsync();
        return Ok(new { payment.PaymentId, payment.Amount, payment.Method, payment.TxnRef });
    }

    [HttpGet("revenue")]
    public async Task<IActionResult> Revenue(DateOnly? from, DateOnly? to)
    {
        var start = (from ?? DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-30))).ToDateTime(TimeOnly.MinValue);
        var end = (to ?? DateOnly.FromDateTime(DateTime.UtcNow)).AddDays(1).ToDateTime(TimeOnly.MinValue);
        if (end <= start || end - start > TimeSpan.FromDays(366))
            return BadRequest(new { message = "Khoảng báo cáo phải từ 1 đến 366 ngày." });
        var rows = await db.Payments.AsNoTracking()
            .Where(item => item.Status == "Succeeded" && item.PaidAt >= start && item.PaidAt < end)
            .Select(item => new { item.PaidAt, item.Amount, item.Type, item.Method })
            .ToListAsync();
        var daily = rows.GroupBy(item => item.PaidAt!.Value.Date)
            .OrderBy(group => group.Key)
            .Select(group => new
            {
                Date = group.Key.ToString("yyyy-MM-dd"),
                Amount = group.Sum(item => item.Type == "Refund" ? -item.Amount : item.Amount)
            });
        return Ok(new
        {
            From = DateOnly.FromDateTime(start),
            To = DateOnly.FromDateTime(end.AddDays(-1)),
            Total = rows.Sum(item => item.Type == "Refund" ? -item.Amount : item.Amount),
            TransactionCount = rows.Count,
            Daily = daily
        });
    }

    [HttpGet("reconciliation")]
    public async Task<IActionResult> Reconciliation()
    {
        var payments = await db.Payments.AsNoTracking()
            .Where(item => item.Method == "Card")
            .OrderByDescending(item => item.CreatedAt)
            .Take(100)
            .Select(item => new
            {
                item.PaymentId, item.Booking.Code, item.TxnRef, item.GatewayRef,
                item.Amount, item.Status, item.CreatedAt
            }).ToListAsync();
        var secret = configuration["Stripe:SecretKey"];
        var stripe = string.IsNullOrWhiteSpace(secret) ? null : new PaymentIntentService(new StripeClient(secret));
        var results = new List<object>();
        foreach (var item in payments)
        {
            string result;
            if (item.GatewayRef is null || !item.GatewayRef.StartsWith("pi_"))
                result = item.Status == "Pending" ? "Chờ cổng thanh toán" : "Thiếu mã giao dịch Stripe";
            else if (stripe is null)
                result = "Chưa cấu hình Stripe";
            else
            {
                try
                {
                    var intent = await stripe.GetAsync(item.GatewayRef);
                    result = intent.Status == "succeeded" && item.Status == "Succeeded"
                        && intent.AmountReceived == (long)item.Amount
                        ? "Khớp" : "Lệch trạng thái hoặc số tiền";
                }
                catch (StripeException)
                {
                    result = "Không tra cứu được Stripe";
                }
            }
            results.Add(new
            {
                item.PaymentId, item.Code, item.TxnRef, item.GatewayRef,
                item.Amount, item.Status, item.CreatedAt, ReconciliationStatus = result
            });
        }
        return Ok(results);
    }

    private Task<Booking?> FindBookingAsync(string code) =>
        db.Bookings.FirstOrDefaultAsync(item => item.Code == code.Trim().ToUpper());

    private async Task LockBookingAsync(int bookingId) =>
        await db.Database.SqlQuery<int>(
            $"SELECT BookingId AS Value FROM Bookings WITH (UPDLOCK, ROWLOCK) WHERE BookingId = {bookingId}")
            .SingleAsync();

    private async Task<decimal> ServiceTotalAsync(int bookingId) =>
        await db.ServiceUsages.Where(item => item.BookingId == bookingId && !item.IsVoided)
            .SumAsync(item => (decimal?)(item.Quantity * item.UnitPrice)) ?? 0m;

    private async Task<decimal> PaidAsync(int bookingId) =>
        await db.Payments.Where(item => item.BookingId == bookingId && item.Status == "Succeeded")
            .SumAsync(item => (decimal?)(item.Type == "Refund" ? -item.Amount : item.Amount)) ?? 0m;

    private async Task RefreshInvoiceAsync(int bookingId)
    {
        var invoice = await db.Invoices.FirstOrDefaultAsync(item => item.BookingId == bookingId);
        if (invoice is null) return;
        invoice.ServiceAmount = await ServiceTotalAsync(bookingId);
        invoice.TotalAmount = invoice.RoomAmount + invoice.ServiceAmount;
        invoice.Status = await PaidAsync(bookingId) >= invoice.TotalAmount
            ? InvoiceStatus.Paid : InvoiceStatus.Issued;
        await db.SaveChangesAsync();
    }

    private async Task AuditAsync(string action, string entity, string id, object? before, object? after)
    {
        db.AuditLogs.Add(new AuditLog
        {
            UserId = User.FindFirstValue("sub"),
            Action = action,
            EntityName = entity,
            EntityId = id,
            OldValues = before is null ? null : JsonSerializer.Serialize(before),
            NewValues = after is null ? null : JsonSerializer.Serialize(after)
        });
        await db.SaveChangesAsync();
    }
}
