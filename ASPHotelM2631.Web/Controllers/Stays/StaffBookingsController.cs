using ASPHotelM2631.Application.Stays;
using ASPHotelM2631.Domain.Constants;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ASPHotelM2631.Web.Controllers.Stays;

[ApiController]
[Authorize(Roles = $"{RoleNames.Receptionist},{RoleNames.Manager},{RoleNames.Admin}")]
[Route("api/staff/bookings")]
// Lễ tân/quản lý dùng các route này cho vòng đời lưu trú sau khi booking được tạo.
// Luồng FR51-FR53/FR57: controller nhận request -> StayService kiểm tra dữ liệu ->
// StayStore khóa booking/loại phòng, cập nhật Bookings, Rooms, Guests, Invoices, Payments.
public sealed class StaffBookingsController(IStayService stays) : ControllerBase
{
    // GET /api/staff/bookings: status lọc trạng thái, q tìm mã/tên/số điện thoại.
    // Store trả tối đa 100 booking cùng thông tin tiền để lễ tân tra cứu.
    [HttpGet]
    public async Task<IActionResult> Search([FromQuery] string? status, [FromQuery] string? q) =>
        Ok(await stays.SearchAsync(status, q));

    // GET /api/staff/bookings/{code}: tra một booking và số dư từ Invoice/Payments.
    [HttpGet("{code}")]
    public async Task<IActionResult> Get(string code) =>
        this.ToActionResult(await stays.GetAsync(code));

    // PUT /api/staff/bookings/{code}/guest: cập nhật giấy tờ, tên, số liên hệ và số khách.
    // Service kiểm tra định dạng; store chỉ cho booking Confirmed/CheckedIn và
    // số người không vượt sức chứa của RoomType.
    [HttpPut("{code}/guest")]
    public async Task<IActionResult> UpdateGuest(string code, GuestInfoRequest request) =>
        this.ToActionResult(await stays.UpdateGuestAsync(code, request));

    // POST /api/staff/bookings/{code}/check-in: lễ tân có thể chọn RoomId hoặc để store chọn.
    // Store kiểm tra booking Confirmed, đúng kỳ ở, đã có giấy tờ và phòng sạch/trống/đúng loại;
    // thành công lưu RoomId, ActualCheckIn và chuyển booking/phòng sang CheckedIn/Occupied.
    [HttpPost("{code}/check-in")]
    public async Task<IActionResult> CheckIn(string code, CheckInRequest request) =>
        this.ToActionResult(await stays.CheckInAsync(code, request));

    // POST /api/staff/bookings/{code}/check-out: CollectedAmount phải đúng bằng số dư.
    // Store ghi khoản thu còn thiếu, lập/cập nhật Invoice, lưu ActualCheckOut và
    // chuyển phòng vừa trả sang Dirty trong cùng giao dịch.
    [HttpPost("{code}/check-out")]
    public async Task<IActionResult> CheckOut(string code, CheckOutRequest request) =>
        this.ToActionResult(await stays.CheckOutAsync(code, request));

    // POST /api/staff/bookings/{code}/extend: kiểm tra đêm mới còn công suất và
    // cộng tiền từng đêm theo giá mùa nếu có, rồi cập nhật CheckOutDate.
    [HttpPost("{code}/extend")]
    public async Task<IActionResult> Extend(string code, ExtendStayRequest request) =>
        this.ToActionResult(await stays.ExtendAsync(code, request));

    // POST /api/staff/bookings/{code}/change-room: phòng mới phải cùng loại, không
    // trùng lịch; khách đang ở chỉ chuyển sang phòng Available. Phòng cũ thành Dirty.
    [HttpPost("{code}/change-room")]
    public async Task<IActionResult> ChangeRoom(string code, ChangeRoomRequest request) =>
        this.ToActionResult(await stays.ChangeRoomAsync(code, request));
}
