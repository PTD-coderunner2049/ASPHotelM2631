using System.Security.Claims;
using ASPHotelM2631.Application.Payments;
using ASPHotelM2631.Domain.Constants;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ASPHotelM2631.Web.Controllers;

[ApiController]
[Route("api")]
// Bắt đầu thanh toán cần JWT khách; URL Stripe trả về là route công khai.
// Luồng FR44: tạo Payment Pending trong DB -> tạo Stripe Checkout -> trình duyệt quay lại
// /stripe/return -> service hỏi Stripe -> PaymentStore chốt Payment và Booking trong DB.
public sealed class PaymentsController(IPaymentService payments, IConfiguration config) : ControllerBase
{
    private string UserId => User.FindFirstValue("sub")!;

    // POST /api/bookings/{code}/payments: chỉ chủ booking được tạo phiên thanh toán.
    // Tạo Payment Pending trước, dùng TxnRef nối DB với Stripe; trả URL checkout cho FE.
    [Authorize(Roles = RoleNames.Customer)]
    [HttpPost("bookings/{code}/payments")]
    public async Task<IActionResult> Start(string code)
    {
        var outcome = await payments.StartAsync(UserId, code);
        return outcome.Code switch
        {
            StartCode.Ok => Ok(outcome.Link),
            StartCode.NotFound => NotFound(new { message = outcome.Error }),
            _ => Conflict(new { message = outcome.Error })
        };
    }

    // GET /api/bookings/{code}/payments: trả lịch sử theo thời gian của booking.
    // Store kiểm tra Guest.UserId trước khi đọc Payments, booking của người khác trả 404.
    [Authorize(Roles = RoleNames.Customer)]
    [HttpGet("bookings/{code}/payments")]
    public async Task<IActionResult> List(string code)
    {
        var list = await payments.ListAsync(UserId, code);
        return list is null
            ? NotFound(new { message = "Không tìm thấy đặt phòng." })
            : Ok(list);
    }

    // GET /api/payments/stripe/return?session_id=...: URL quay về sau Checkout.
    // Route công khai vì redirect từ Stripe không mang JWT; service dùng session_id để hỏi
    // Stripe về trạng thái thực, rồi mới ghi DB. Không tin tham số status do trình duyệt gửi.
    [AllowAnonymous]
    [HttpGet("payments/stripe/return")]
    public async Task<IActionResult> Return([FromQuery(Name = "session_id")] string sessionId)
    {
        var result = await payments.HandleReturnAsync(sessionId);
        if (result is null)
            return BadRequest(new { message = "Không xác nhận được thanh toán." });

        // Có FrontendResultUrl thì quay lại màn hình kết quả; nếu không, trả JSON.
        var frontend = config["Stripe:FrontendResultUrl"];
        return string.IsNullOrWhiteSpace(frontend)
            ? Ok(result)
            : Redirect($"{frontend}?code={Uri.EscapeDataString(result.BookingCode)}&status={Uri.EscapeDataString(result.PaymentStatus)}");
    }

    // GET /api/payments/stripe/cancel: chỉ báo khách đã rời Checkout.
    // Không đổi Payment/Booking vì URL này không chứng minh giao dịch thất bại.
    [AllowAnonymous]
    [HttpGet("payments/stripe/cancel")]
    public IActionResult Cancel() => Ok(new { message = "Bạn đã hủy thanh toán." });
}
