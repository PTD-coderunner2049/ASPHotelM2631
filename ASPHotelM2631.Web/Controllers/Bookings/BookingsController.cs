using System.Security.Claims;
using ASPHotelM2631.Application.Bookings;
using ASPHotelM2631.Domain.Constants;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ASPHotelM2631.Web.Controllers;

[ApiController]
[Authorize(Roles = RoleNames.Customer)]
[Route("api/bookings")]
// Booking online thuộc về khách trong JWT; UserId được truyền xuống service/store ở mọi route.
// Luồng FR43: controller lấy sub trong JWT -> BookingService xác thực ngày/số khách ->
// BookingStore kiểm tra công suất và đọc/ghi Bookings bằng EF Core.
public sealed class BookingsController(IBookingService bookings, IWebHostEnvironment env) : ControllerBase
{
    private string UserId => User.FindFirstValue("sub")!;

    // POST /api/bookings: khách chọn RoomTypeId, ngày ở và số người.
    // Online booking giữ công suất của loại phòng, chưa gán RoomId vật lý; khi đủ điều kiện,
    // store tạo booking Held có thời hạn. HTTP 409 báo hết phòng hoặc quá số hold cho phép.
    [HttpPost]
    public async Task<IActionResult> Create(CreateBookingRequest request)
    {
        var o = await bookings.CreateAsync(UserId, request);
        return o.Code switch
        {
            BookingResultCode.Ok => CreatedAtAction(nameof(Get), new { code = o.Booking!.Code }, o.Booking),
            BookingResultCode.Invalid or BookingResultCode.TooManyGuests => BadRequest(new { message = o.Error }),
            BookingResultCode.NotFound => NotFound(new { message = o.Error }),
            BookingResultCode.SoldOut or BookingResultCode.TooManyHolds => Conflict(new { message = o.Error }),
            _ => StatusCode(503, new { message = o.Error })
        };
    }

    // GET /api/bookings: lấy theo userId trong JWT, phân trang bằng page/pageSize.
    // Store lọc theo Guest.UserId để không lộ booking của khách khác.
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] int page = 1, [FromQuery] int pageSize = 20) =>
        Ok(await bookings.ListAsync(UserId, page, pageSize));

    // GET /api/bookings/{code}: tra mã trong phạm vi UserId của JWT.
    // Biết mã của người khác vẫn nhận 404 vì store không trả booking không thuộc mình.
    [HttpGet("{code}")]
    public async Task<IActionResult> Get(string code)
    {
        var b = await bookings.GetAsync(UserId, code);
        return b is null ? NotFound(new { message = "Không tìm thấy đặt phòng." }) : Ok(b);
    }

    // DELETE /api/bookings/{code}: chỉ hủy Held còn hạn hoặc Confirmed trước ngày check-in.
    // Store cập nhật có điều kiện để hai yêu cầu hủy đồng thời không sửa cùng booking hai lần.
    [HttpDelete("{code}")]
    public async Task<IActionResult> Cancel(string code)
    {
        var o = await bookings.CancelAsync(UserId, code);
        return o.Code switch
        {
            BookingResultCode.Ok => NoContent(),
            BookingResultCode.NotFound => NotFound(new { message = o.Error }),
            _ => Conflict(new { message = o.Error })
        };
    }

    // POST /api/bookings/{code}/simulated-payment: chỉ mở trong Development.
    // Dùng để thử Held -> Confirmed; luồng thanh toán thật đi qua Stripe return.
    [HttpPost("{code}/simulated-payment")]
    public async Task<IActionResult> SimulatedPayment(string code)
    {
        if (!env.IsDevelopment()) return NotFound();

        var o = await bookings.ConfirmAsync(UserId, code);
        return o.Code switch
        {
            BookingResultCode.Ok => Ok(o.Booking),
            BookingResultCode.NotFound => NotFound(new { message = o.Error }),
            _ => Conflict(new { message = o.Error })
        };
    }
}
