using System.Security.Claims;
using ASPHotelM2631.Application.Admin.Staff;
using ASPHotelM2631.Application.Common;
using ASPHotelM2631.Domain.Constants;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ASPHotelM2631.Web.Controllers.Admin;

[ApiController]
[Authorize(Roles = RoleNames.Admin)]
[Route("api/admin/staff")]
public sealed class StaffAdminController(IStaffAdminService service) : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<StaffDto>> List(string? role, bool? isActive, string? search) =>
        service.ListAsync(role, isActive, search);

    [HttpGet("{id}")]
    public Task<IActionResult> Get(string id) =>
        Result(service.GetAsync(id));

    [HttpPost]
    public Task<IActionResult> Create(StaffCreateRequest request) =>
        Result(service.CreateAsync(request));

    [HttpPut("{id}")]
    public Task<IActionResult> Update(string id, StaffUpdateRequest request) =>
        Result(service.UpdateAsync(id, request));

    [HttpPut("{id}/role")]
    public Task<IActionResult> Role(string id, StaffRoleRequest request) =>
        Result(service.ChangeRoleAsync(id, request.Role, User.FindFirstValue("sub")!));

    [HttpPost("{id}/reset-password")]
    public Task<IActionResult> Reset(string id) =>
        Result(service.ResetPasswordAsync(id));

    [HttpPatch("{id}/status")]
    public Task<IActionResult> Status(string id, StaffStatusRequest request) =>
        Result(service.SetStatusAsync(id, request.IsActive, User.FindFirstValue("sub")!));

    [HttpDelete("{id}")]
    public Task<IActionResult> Delete(string id) =>
        Result(service.DeleteAsync(id));

    private async Task<IActionResult> Result<T>(Task<OpResult<T>> task)
    {
        var result = await task;
        return result.Status switch
        {
            OpStatus.Ok => Ok(result.Data),
            OpStatus.NotFound => NotFound(new { message = result.Error }),
            OpStatus.Invalid => BadRequest(new { message = result.Error }),
            _ => Conflict(new { message = result.Error })
        };
    }
}
