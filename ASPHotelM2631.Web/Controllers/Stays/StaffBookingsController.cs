using ASPHotelM2631.Application.Stays;
using ASPHotelM2631.Domain.Constants;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ASPHotelM2631.Web.Controllers.Stays;

[ApiController]
[Authorize(Roles = $"{RoleNames.Receptionist},{RoleNames.Manager},{RoleNames.Admin}")]
[Route("api/staff/bookings")]
// Lễ tân/quản lý dùng các route này cho vòng đời lưu trú sau khi booking được tạo.
public sealed class StaffBookingsController(IStayService stays) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Search([FromQuery] string? status, [FromQuery] string? q) =>
        Ok(await stays.SearchAsync(status, q));

    [HttpGet("{code}")]
    public async Task<IActionResult> Get(string code) =>
        this.ToActionResult(await stays.GetAsync(code));

    // Ghi giấy tờ và số khách trước khi check-in; StayService kiểm tra dữ liệu đầu vào.
    [HttpPut("{code}/guest")]
    public async Task<IActionResult> UpdateGuest(string code, GuestInfoRequest request) =>
        this.ToActionResult(await stays.UpdateGuestAsync(code, request));

    // Store chỉ nhận phòng sạch, trống, đúng loại và booking Confirmed trong ngày ở.
    [HttpPost("{code}/check-in")]
    public async Task<IActionResult> CheckIn(string code, CheckInRequest request) =>
        this.ToActionResult(await stays.CheckInAsync(code, request));

    // Chốt khoản còn phải thu, hóa đơn, thời điểm trả và chuyển phòng sang cần dọn.
    [HttpPost("{code}/check-out")]
    public async Task<IActionResult> CheckOut(string code, CheckOutRequest request) =>
        this.ToActionResult(await stays.CheckOutAsync(code, request));

    // Gia hạn/đổi phòng đều kiểm tra lại lịch trống trước khi lưu.
    [HttpPost("{code}/extend")]
    public async Task<IActionResult> Extend(string code, ExtendStayRequest request) =>
        this.ToActionResult(await stays.ExtendAsync(code, request));

    [HttpPost("{code}/change-room")]
    public async Task<IActionResult> ChangeRoom(string code, ChangeRoomRequest request) =>
        this.ToActionResult(await stays.ChangeRoomAsync(code, request));
}
