using System.Security.Claims;
using ASPHotelM2631.Application.Rooms;
using ASPHotelM2631.Domain.Constants;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ASPHotelM2631.Web.Controllers.Rooms;

[ApiController]
[Authorize(Roles = Staff)]
[Route("api")]
public sealed class RoomOperationsController(IRoomOperationService rooms) : ControllerBase
{
    private const string Staff =
        $"{RoleNames.Receptionist},{RoleNames.Housekeeping},{RoleNames.Manager},{RoleNames.Admin}";
    private const string Cleaners = $"{RoleNames.Housekeeping},{RoleNames.Manager},{RoleNames.Admin}";
    private const string Resolvers = $"{RoleNames.Receptionist},{RoleNames.Manager},{RoleNames.Admin}";

    // Bảng phòng cho nhân viên: trạng thái hiện tại, khách đang ở và lượt đến hôm nay.
    [HttpGet("staff/rooms/board")]
    public async Task<IActionResult> Board() => Ok(await rooms.GetBoardAsync());

    [HttpGet("staff/rooms/{id:int}")]
    public async Task<IActionResult> Detail(int id)
    {
        var room = await rooms.GetDetailAsync(id);
        return room is null ? NotFound(new { message = "Không tìm thấy phòng." }) : Ok(room);
    }

    // Chỉ buồng phòng/quản lý/admin được gửi Dirty, Cleaning hoặc Available.
    [Authorize(Roles = Cleaners)]
    [HttpGet("housekeeping/rooms")]
    public async Task<IActionResult> CleaningList() => Ok(await rooms.GetCleaningListAsync());

    [Authorize(Roles = Cleaners)]
    [HttpPut("housekeeping/rooms/{id:int}/status")]
    public async Task<IActionResult> SetStatus(int id, UpdateRoomStatusRequest request) =>
        this.ToActionResult(await rooms.SetCleaningStatusAsync(id, request));

    // Buồng phòng báo sự cố tại phòng; lễ tân/quản lý/admin xử lý báo cáo.
    [HttpPost("staff/rooms/{id:int}/incidents")]
    public async Task<IActionResult> Report(int id, ReportIncidentRequest request) =>
        this.ToActionResult(await rooms.ReportAsync(id, request, User.FindFirstValue("sub")!));

    [HttpGet("staff/incidents")]
    public async Task<IActionResult> Incidents([FromQuery] bool openOnly = true) =>
        Ok(await rooms.ListIncidentsAsync(openOnly));

    [HttpPatch("staff/incidents/{id:int}")]
    public async Task<IActionResult> Update(int id, UpdateIncidentRequest request) =>
        this.ToActionResult(await rooms.UpdateAsync(id, request));

    [Authorize(Roles = Resolvers)]
    [HttpPost("staff/incidents/{id:int}/resolve")]
    public async Task<IActionResult> Resolve(int id, ResolveIncidentRequest request) =>
        this.ToActionResult(await rooms.ResolveAsync(id, request));
}
