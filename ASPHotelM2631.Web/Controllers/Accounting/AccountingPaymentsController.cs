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
public sealed class AccountingPaymentsController(AppDbContext db) : AccountingControllerBase(db)
{
    // POST /api/accounting/bookings/{code}/payments: ghi khoản Cash/Transfer ngoài Stripe.
    // Reference do client cấp thành TxnRef duy nhất để chặn gửi lặp. Trong transaction,
    // khóa booking, kiểm tra Invoice và số dư, lưu Payment thành công cùng AuditLog;
    // nếu thu đủ thì đánh dấu Invoice Paid.
    [HttpPost("bookings/{code}/payments")]
    public async Task<IActionResult> RecordPayment(string code, ManualPaymentRequest request)
    {
        // Chỉ Cash/Transfer và số tiền dương. Reference là GUID do client tạo,
        // được ghép thành TxnRef để lần gửi lại cùng yêu cầu bị chặn là giao dịch trùng.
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
        // Không thu khi chưa có Invoice/Invoice Void và không thu quá số dư.
        // PaidAsync đã trừ Refund, nên số còn thiếu phản ánh cả giao dịch hoàn tiền.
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
        // Lưu dấu vết thao tác trước khi commit giao dịch.
        await AuditAsync("Payment.Record", "Payment", payment.PaymentId.ToString(), null,
            new { payment.Amount, payment.Method, payment.TxnRef });
        await transaction.CommitAsync();
        return Ok(new { payment.PaymentId, payment.Amount, payment.Method, payment.TxnRef });
    }
}
