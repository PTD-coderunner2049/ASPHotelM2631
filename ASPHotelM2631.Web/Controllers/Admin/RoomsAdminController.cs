using ASPHotelM2631.Application.Admin.Rooms;
using ASPHotelM2631.Application.Common;
using ASPHotelM2631.Domain.Constants;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace ASPHotelM2631.Web.Controllers.Admin;

[ApiController, Authorize(Roles = RoleNames.Admin + "," + RoleNames.Receptionist), Route("api/admin/rooms")]
public sealed class RoomsAdminController(IRoomAdminService service) : ControllerBase
{
    [HttpGet] public Task<IReadOnlyList<RoomDto>> List(int? floor, int? roomTypeId, string? status, bool? isActive) => service.ListAsync(floor, roomTypeId, status, isActive);
    [HttpGet("{id:int}")] public Task<IActionResult> Get(int id) => Result(service.GetAsync(id)); [HttpPost] public Task<IActionResult> Create(RoomRequest r) => Result(service.CreateAsync(r)); [HttpPut("{id:int}")] public Task<IActionResult> Update(int id, RoomRequest r) => Result(service.UpdateAsync(id, r)); [HttpPatch("{id:int}/status")] public Task<IActionResult> Status(int id, RoomStatusRequest r) => Result(service.SetStatusAsync(id, r.Status)); [HttpPatch("{id:int}/active")] public Task<IActionResult> Active(int id, RoomActiveRequest r) => Result(service.SetActiveAsync(id, r.IsActive)); [HttpDelete("{id:int}")] public Task<IActionResult> Delete(int id) => Result(service.DeleteAsync(id));
    private async Task<IActionResult> Result<T>(Task<OpResult<T>> t) { var r = await t; return r.Status switch { OpStatus.Ok => Ok(r.Data), OpStatus.NotFound => NotFound(new { message = r.Error }), OpStatus.Invalid => BadRequest(new { message = r.Error }), _ => Conflict(new { message = r.Error }) }; }
}
