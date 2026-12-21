using System.Security.Cryptography;
using ASPHotelM2631.Application.Admin.Users;
using ASPHotelM2631.Application.Common;
using ASPHotelM2631.Domain.Constants;
using ASPHotelM2631.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace ASPHotelM2631.Infrastructure.Identity.Accounts;

public sealed class UserAdminStore(UserManager<ApplicationUser> users, AppDbContext db) : IUserAdminStore
{
    private async Task<ApplicationUser?> FindAsync(string id)
    {
        var user = await users.FindByIdAsync(id);
        return user is not null && await users.IsInRoleAsync(user, RoleNames.Customer) ? user : null;
    }

    public async Task<IReadOnlyList<UserAdminDto>> ListAsync(bool? active, string? search)
    {
        var query = db.Users.AsNoTracking().AsQueryable();
        if (active is { } value) query = query.Where(x => x.IsActive == value);
        if (!string.IsNullOrWhiteSpace(search)) query = query.Where(x => x.FullName.Contains(search) || x.Email!.Contains(search));
        var result = new List<UserAdminDto>();
        foreach (var user in await query.ToListAsync())
            if (await users.IsInRoleAsync(user, RoleNames.Customer)) result.Add(Map(user));
        return result;
    }

    public async Task<UserAdminDto?> GetAsync(string id) => (await FindAsync(id)) is { } user ? Map(user) : null;

    public async Task<OpResult<UserAdminDto>> UpdateAsync(string id, UserAdminUpdateRequest request)
    {
        var user = await FindAsync(id);
        if (user is null) return Missing<UserAdminDto>();
        var duplicate = await users.FindByEmailAsync(request.Email!);
        if (duplicate is not null && duplicate.Id != id) return OpResult<UserAdminDto>.Conflict("Email đã tồn tại.");
        user.FullName = request.FullName!; user.Email = request.Email; user.UserName = request.Email; user.PhoneNumber = request.PhoneNumber;
        var updated = await users.UpdateAsync(user);
        return updated.Succeeded ? OpResult<UserAdminDto>.Ok(Map(user)) : OpResult<UserAdminDto>.Invalid("Không thể cập nhật tài khoản.");
    }

    public async Task<OpResult<UserAdminPasswordDto>> ResetPasswordAsync(string id)
    {
        var user = await FindAsync(id);
        if (user is null) return Missing<UserAdminPasswordDto>();
        var password = "Tmp!" + Convert.ToHexString(RandomNumberGenerator.GetBytes(8));
        var reset = await users.ResetPasswordAsync(user, await users.GeneratePasswordResetTokenAsync(user), password);
        return reset.Succeeded ? OpResult<UserAdminPasswordDto>.Ok(new(Map(user), password)) : OpResult<UserAdminPasswordDto>.Invalid("Không thể đặt lại mật khẩu.");
    }

    public async Task<OpResult<UserAdminDto>> SetStatusAsync(string id, bool active)
    {
        var user = await FindAsync(id); if (user is null) return Missing<UserAdminDto>();
        user.IsActive = active; var updated = await users.UpdateAsync(user);
        return updated.Succeeded ? OpResult<UserAdminDto>.Ok(Map(user)) : OpResult<UserAdminDto>.Invalid("Không thể cập nhật trạng thái.");
    }

    private static UserAdminDto Map(ApplicationUser user) => new(user.Id, user.FullName, user.Email!, user.PhoneNumber, user.IsActive);
    private static OpResult<T> Missing<T>() => OpResult<T>.NotFound("Không tìm thấy tài khoản người dùng.");
}
