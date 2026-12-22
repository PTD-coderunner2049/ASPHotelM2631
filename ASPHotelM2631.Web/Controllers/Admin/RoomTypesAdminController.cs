using ASPHotelM2631.Application.Admin.RoomTypes;
using ASPHotelM2631.Application.Common;
using ASPHotelM2631.Domain.Constants;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ASPHotelM2631.Web.Controllers.Admin;

[ApiController, Authorize(Roles = RoleNames.Admin + "," + RoleNames.Manager)]
[Route("api/admin/room-types")]
public sealed class RoomTypesAdminController(IRoomTypeAdminService service) : ControllerBase
{
    [HttpGet] public Task<IReadOnlyList<RoomTypeDto>> List(bool? isActive) => service.ListAsync(isActive);
    [HttpGet("{id:int}")] public Task<IActionResult> Get(int id) => Result(service.GetAsync(id));
    [HttpPost] public Task<IActionResult> Create(RoomTypeRequest request) => Result(service.CreateAsync(request));
    [HttpPut("{id:int}")] public Task<IActionResult> Update(int id, RoomTypeRequest request) => Result(service.UpdateAsync(id, request));
    [HttpPatch("{id:int}/status")] public Task<IActionResult> Status(int id, RoomTypeStatusRequest request) => Result(service.SetStatusAsync(id, request.IsActive));
    [HttpDelete("{id:int}")] public Task<IActionResult> Delete(int id) => Result(service.DeleteAsync(id));
    private async Task<IActionResult> Result<T>(Task<OpResult<T>> task) { var r = await task; return r.Status switch { OpStatus.Ok => Ok(r.Data), OpStatus.NotFound => NotFound(new { message = r.Error }), OpStatus.Invalid => BadRequest(new { message = r.Error }), _ => Conflict(new { message = r.Error }) }; }
}
