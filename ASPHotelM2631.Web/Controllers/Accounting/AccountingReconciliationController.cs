using ASPHotelM2631.Domain.Constants;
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
public sealed class AccountingReconciliationController(AppDbContext db, IConfiguration configuration) : AccountingControllerBase(db)
{
    // GET /api/accounting/reconciliation: đọc tối đa 100 Payment Card mới nhất.
    // Với GatewayRef dạng pi_, hỏi PaymentIntent trên Stripe để so trạng thái và tiền nhận;
    // bản ghi thiếu mã/cấu hình/lỗi Stripe được gắn nhãn riêng. Chỉ báo cáo lệch, không tự sửa DB.
    [HttpGet("reconciliation")]
    public async Task<IActionResult> Reconciliation()
    {
        // F771: lấy 100 Payment có Method=Card gần nhất trong DB cùng mã Booking.
        // Đây là dữ liệu nội bộ để đối chiếu, không phải kết quả trả từ Stripe.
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
                    // Chỉ "Khớp" khi Stripe đã succeeded, DB đã Succeeded và
                    // AmountReceived đúng Amount VND. Còn lại gắn nhãn lệch để kiểm tra tay.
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
}
