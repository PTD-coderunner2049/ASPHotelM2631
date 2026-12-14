using ASPHotelM2631.Application.Admin.Services;
using ASPHotelM2631.Application.Common;
using ASPHotelM2631.Domain.Constants;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace ASPHotelM2631.Web.Controllers.Admin;

[ApiController, Authorize(Roles = RoleNames.Admin + "," + RoleNames.Manager), Route("api/admin/services")]
public sealed class ServicesAdminController(IServiceAdminService service) : ControllerBase
{
    [HttpGet] public Task<IReadOnlyList<ServiceDto>> List(bool? isActive, string? name) => service.ListAsync(isActive, name); [HttpGet("{id:int}")] public Task<IActionResult> Get(int id) => Result(service.GetAsync(id)); [HttpPost] public Task<IActionResult> Create(ServiceRequest r) => Result(service.CreateAsync(r)); [HttpPut("{id:int}")] public Task<IActionResult> Update(int id, ServiceRequest r) => Result(service.UpdateAsync(id, r)); [HttpPatch("{id:int}/status")] public Task<IActionResult> Status(int id, ServiceStatusRequest r) => Result(service.SetStatusAsync(id, r.IsActive)); [HttpDelete("{id:int}")] public Task<IActionResult> Delete(int id) => Result(service.DeleteAsync(id));
    private async Task<IActionResult> Result<T>(Task<OpResult<T>> t) { var r = await t; return r.Status switch { OpStatus.Ok => Ok(r.Data), OpStatus.NotFound => NotFound(new { message = r.Error }), OpStatus.Invalid => BadRequest(new { message = r.Error }), _ => Conflict(new { message = r.Error }) }; }
}
[ApiController, AllowAnonymous, Route("api/services")]
public sealed class ServicesController(IServiceAdminService service) : ControllerBase { [HttpGet] public Task<IReadOnlyList<ServiceDto>> List() => service.ListActiveAsync(); }
