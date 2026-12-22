using System.Security.Claims;
using ASPHotelM2631.Application.Admin.Users;
using ASPHotelM2631.Application.Common;
using ASPHotelM2631.Domain.Constants;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ASPHotelM2631.Web.Controllers.Admin;

[ApiController, Authorize(Roles = RoleNames.Admin), Route("api/admin/users")]
public sealed class UserAdminController(IUserAdminService service) : ControllerBase
{
    [HttpGet] public Task<IReadOnlyList<UserAdminDto>> List(bool? isActive, string? search) => service.ListAsync(isActive, search);
    [HttpGet("{id}")] public Task<IActionResult> Get(string id) => Result(service.GetAsync(id));
    [HttpPut("{id}")] public Task<IActionResult> Update(string id, UserAdminUpdateRequest request) => Result(service.UpdateAsync(id, request));
    [HttpPost("{id}/reset-password")] public Task<IActionResult> Reset(string id) => Result(service.ResetPasswordAsync(id));
    [HttpPatch("{id}/status")] public Task<IActionResult> Status(string id, UserAdminStatusRequest request) => Result(service.SetStatusAsync(id, request.IsActive, User.FindFirstValue("sub")!));

    private async Task<IActionResult> Result<T>(Task<OpResult<T>> task)
    {
        var result = await task;
        return result.Status switch { OpStatus.Ok => Ok(result.Data), OpStatus.NotFound => NotFound(new { message = result.Error }), OpStatus.Invalid => BadRequest(new { message = result.Error }), _ => Conflict(new { message = result.Error }) };
    }
}
