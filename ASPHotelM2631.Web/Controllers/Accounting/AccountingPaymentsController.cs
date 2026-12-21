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
public sealed class AccountingPaymentsController(AppDbContext db) : AccountingControllerBase(db)
{
    [HttpPost("bookings/{code}/payments")]
    public async Task<IActionResult> RecordPayment(string code, ManualPaymentRequest request)
    {
        // Kế toán ghi khoản thu Cash/Transfer bằng mã Reference để tránh ghi hai lần.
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
        // Chỉ thu phần còn thiếu trên hóa đơn đã lập.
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
