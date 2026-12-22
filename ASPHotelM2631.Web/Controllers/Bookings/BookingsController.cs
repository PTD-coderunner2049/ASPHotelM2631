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
public sealed class BookingsController(IBookingService bookings, IWebHostEnvironment env) : ControllerBase
{
    private string UserId => User.FindFirstValue("sub")!;

    // Giao diện gửi cả RoomId để giữ đúng phòng khách chọn; client cũ chỉ gửi
    // RoomTypeId thì hệ thống tự chọn phòng. Booking Held chờ trả tiền.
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

    // Chỉ trả booking của chính khách đang đăng nhập.
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] int page = 1, [FromQuery] int pageSize = 20) =>
        Ok(await bookings.ListAsync(UserId, page, pageSize));

    [HttpGet("{code}")]
    public async Task<IActionResult> Get(string code)
    {
        var b = await bookings.GetAsync(UserId, code);
        return b is null ? NotFound(new { message = "Không tìm thấy đặt phòng." }) : Ok(b);
    }

    // Hủy được booking hợp lệ trước ngày nhận phòng; store cập nhật có điều kiện.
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

    // Chỉ mở ở Development để thử luồng xác nhận mà không gọi Stripe.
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
