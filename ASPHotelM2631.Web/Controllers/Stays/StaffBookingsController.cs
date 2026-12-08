using ASPHotelM2631.Application.Stays;
using ASPHotelM2631.Domain.Constants;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ASPHotelM2631.Web.Controllers.Stays;

[ApiController]
[Authorize(Roles = $"{RoleNames.Receptionist},{RoleNames.Manager},{RoleNames.Admin}")]
[Route("api/staff/bookings")]
public sealed class StaffBookingsController(IStayService stays) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Search([FromQuery] string? status, [FromQuery] string? q) =>
        Ok(await stays.SearchAsync(status, q));

    [HttpGet("{code}")]
    public async Task<IActionResult> Get(string code) =>
        this.ToActionResult(await stays.GetAsync(code));

    [HttpPut("{code}/guest")]
    public async Task<IActionResult> UpdateGuest(string code, GuestInfoRequest request) =>
        this.ToActionResult(await stays.UpdateGuestAsync(code, request));

    [HttpPost("{code}/check-in")]
    public async Task<IActionResult> CheckIn(string code, CheckInRequest request) =>
        this.ToActionResult(await stays.CheckInAsync(code, request));

    [HttpPost("{code}/check-out")]
    public async Task<IActionResult> CheckOut(string code, CheckOutRequest request) =>
        this.ToActionResult(await stays.CheckOutAsync(code, request));

    [HttpPost("{code}/extend")]
    public async Task<IActionResult> Extend(string code, ExtendStayRequest request) =>
        this.ToActionResult(await stays.ExtendAsync(code, request));

    [HttpPost("{code}/change-room")]
    public async Task<IActionResult> ChangeRoom(string code, ChangeRoomRequest request) =>
        this.ToActionResult(await stays.ChangeRoomAsync(code, request));
}