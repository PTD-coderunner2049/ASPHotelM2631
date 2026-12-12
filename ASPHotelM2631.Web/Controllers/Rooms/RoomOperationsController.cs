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

    // F54
    [HttpGet("staff/rooms/board")]
    public async Task<IActionResult> Board() => Ok(await rooms.GetBoardAsync());

    [HttpGet("staff/rooms/{id:int}")]
    public async Task<IActionResult> Detail(int id)
    {
        var room = await rooms.GetDetailAsync(id);
        return room is null ? NotFound(new { message = "Không tìm thấy phòng." }) : Ok(room);
    }

    // F55
    [Authorize(Roles = Cleaners)]
    [HttpGet("housekeeping/rooms")]
    public async Task<IActionResult> CleaningList() => Ok(await rooms.GetCleaningListAsync());

    [Authorize(Roles = Cleaners)]
    [HttpPut("housekeeping/rooms/{id:int}/status")]
    public async Task<IActionResult> SetStatus(int id, UpdateRoomStatusRequest request) =>
        this.ToActionResult(await rooms.SetCleaningStatusAsync(id, request));

    // F56
    [HttpPost("staff/rooms/{id:int}/incidents")]
    public async Task<IActionResult> Report(int id, ReportIncidentRequest request) =>
        this.ToActionResult(await rooms.ReportAsync(id, request, User.FindFirstValue("sub")!));

    [HttpGet("staff/incidents")]
    public async Task<IActionResult> Incidents([FromQuery] bool openOnly = true) =>
        Ok(await rooms.ListIncidentsAsync(openOnly));

    [Authorize(Roles = Resolvers)]
    [HttpPost("staff/incidents/{id:int}/resolve")]
    public async Task<IActionResult> Resolve(int id, ResolveIncidentRequest request) =>
        this.ToActionResult(await rooms.ResolveAsync(id, request));
}
