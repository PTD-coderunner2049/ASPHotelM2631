using System.Security.Cryptography;
using ASPHotelM2631.Application.Admin.Staff;
using ASPHotelM2631.Application.Common;
using ASPHotelM2631.Domain.Constants;
using ASPHotelM2631.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace ASPHotelM2631.Infrastructure.Identity.Accounts;

public sealed class StaffAdminStore(
    UserManager<ApplicationUser> users,
    RoleManager<IdentityRole> roles,
    AppDbContext db) : IStaffAdminStore
{
    private static bool IsStaffRole(string role) =>
        role is RoleNames.Receptionist or RoleNames.Housekeeping or RoleNames.Accountant or RoleNames.Manager;

    private async Task<(ApplicationUser? User, string? Role)> FindStaffAsync(string id)
    {
        var user = await users.FindByIdAsync(id);
        if (user is null) return (null, null);
        var assigned = await users.GetRolesAsync(user);
        if (assigned.Contains(RoleNames.Admin) || assigned.Contains(RoleNames.Customer))
            return (null, null);
        return (user, assigned.FirstOrDefault(IsStaffRole));
    }

    public async Task<IReadOnlyList<StaffDto>> ListAsync(string? role, bool? active, string? search)
    {
        var query = db.Users.AsNoTracking().AsQueryable();
        if (active is { } enabled) query = query.Where(user => user.IsActive == enabled);
        if (!string.IsNullOrWhiteSpace(search))
            query = query.Where(user => user.FullName.Contains(search) || user.Email!.Contains(search));

        var result = new List<StaffDto>();
        foreach (var user in await query.ToListAsync())
        {
            var assigned = await users.GetRolesAsync(user);
            if (assigned.Contains(RoleNames.Admin) || assigned.Contains(RoleNames.Customer)) continue;
            var staffRole = assigned.FirstOrDefault(IsStaffRole);
            if (staffRole is not null && (role is null || staffRole == role))
                result.Add(Map(user, staffRole));
        }
        return result;
    }

    public async Task<StaffDto?> GetAsync(string id)
    {
        var (user, role) = await FindStaffAsync(id);
        return user is null || role is null ? null : Map(user, role);
    }

    public async Task<OpResult<TemporaryPasswordDto>> CreateAsync(StaffCreateRequest request)
    {
        if (await users.FindByEmailAsync(request.Email!) is not null)
            return OpResult<TemporaryPasswordDto>.Conflict("Email đã tồn tại.");
        if (!await roles.RoleExistsAsync(request.Role!))
        {
            var createdRole = await roles.CreateAsync(new IdentityRole(request.Role!));
            if (!createdRole.Succeeded)
                return OpResult<TemporaryPasswordDto>.Invalid("Không thể tạo vai trò nhân viên.");
        }

        var user = new ApplicationUser
        {
            UserName = request.Email,
            Email = request.Email,
            EmailConfirmed = true,
            FullName = request.FullName!,
            PhoneNumber = request.Phone
        };
        var password = GeneratePassword();
        var created = await users.CreateAsync(user, password);
        if (!created.Succeeded)
            return OpResult<TemporaryPasswordDto>.Invalid("Không thể tạo tài khoản nhân viên.");

        var assigned = await users.AddToRoleAsync(user, request.Role!);
        if (!assigned.Succeeded)
        {
            await users.DeleteAsync(user);
            return OpResult<TemporaryPasswordDto>.Invalid("Không thể gán vai trò.");
        }
        return OpResult<TemporaryPasswordDto>.Ok(new(Map(user, request.Role!), password));
    }

    public async Task<OpResult<StaffDto>> UpdateAsync(string id, StaffUpdateRequest request)
    {
        var (user, role) = await FindStaffAsync(id);
        if (user is null || role is null) return MissingStaff();
        user.FullName = request.FullName!;
        user.PhoneNumber = request.Phone;
        var updated = await users.UpdateAsync(user);
        return updated.Succeeded
            ? OpResult<StaffDto>.Ok(Map(user, role))
            : OpResult<StaffDto>.Invalid("Không thể cập nhật nhân viên.");
    }

    public async Task<OpResult<StaffDto>> ChangeRoleAsync(string id, string role)
    {
        var (user, oldRole) = await FindStaffAsync(id);
        if (user is null || oldRole is null) return MissingStaff();
        if (!await roles.RoleExistsAsync(role))
        {
            var created = await roles.CreateAsync(new IdentityRole(role));
            if (!created.Succeeded) return OpResult<StaffDto>.Invalid("Không thể tạo vai trò.");
        }
        var previousRoles = (await users.GetRolesAsync(user)).Where(IsStaffRole).ToArray();
        var removed = await users.RemoveFromRolesAsync(user, previousRoles);
        if (!removed.Succeeded) return OpResult<StaffDto>.Invalid("Không thể đổi vai trò.");
        var added = await users.AddToRoleAsync(user, role);
        if (!added.Succeeded)
        {
            await users.AddToRolesAsync(user, previousRoles);
            return OpResult<StaffDto>.Invalid("Không thể đổi vai trò.");
        }
        await users.UpdateSecurityStampAsync(user);
        return OpResult<StaffDto>.Ok(Map(user, role));
    }

    public async Task<OpResult<TemporaryPasswordDto>> ResetPasswordAsync(string id)
    {
        var (user, role) = await FindStaffAsync(id);
        if (user is null || role is null)
            return OpResult<TemporaryPasswordDto>.NotFound("Không tìm thấy tài khoản nhân viên.");
        var password = GeneratePassword();
        var token = await users.GeneratePasswordResetTokenAsync(user);
        var reset = await users.ResetPasswordAsync(user, token, password);
        if (!reset.Succeeded)
            return OpResult<TemporaryPasswordDto>.Invalid("Không thể đặt lại mật khẩu.");
        await users.UpdateSecurityStampAsync(user);
        return OpResult<TemporaryPasswordDto>.Ok(new(Map(user, role), password));
    }

    public async Task<OpResult<StaffDto>> SetStatusAsync(string id, bool active)
    {
        var (user, role) = await FindStaffAsync(id);
        if (user is null || role is null) return MissingStaff();
        user.IsActive = active;
        var updated = await users.UpdateAsync(user);
        if (!updated.Succeeded) return OpResult<StaffDto>.Invalid("Không thể cập nhật trạng thái.");
        await users.UpdateSecurityStampAsync(user);
        return OpResult<StaffDto>.Ok(Map(user, role));
    }

    public async Task<OpResult<bool>> DeleteAsync(string id)
    {
        var (user, role) = await FindStaffAsync(id);
        if (user is null || role is null)
            return OpResult<bool>.NotFound("Không tìm thấy tài khoản nhân viên.");
        if (await db.Bookings.AnyAsync(booking => booking.CounterCreatedByUserId == id)
            || await db.RoomIncidents.AnyAsync(incident => incident.ReportedByUserId == id)
            || await db.AuditLogs.AnyAsync(log => log.UserId == id))
            return OpResult<bool>.Conflict("Tài khoản đã có dữ liệu, hãy vô hiệu hóa thay vì xóa.");
        var deleted = await users.DeleteAsync(user);
        return deleted.Succeeded
            ? OpResult<bool>.Ok(true)
            : OpResult<bool>.Conflict("Không thể xóa tài khoản.");
    }

    private static OpResult<StaffDto> MissingStaff() =>
        OpResult<StaffDto>.NotFound("Không tìm thấy tài khoản nhân viên.");

    private static StaffDto Map(ApplicationUser user, string role) =>
        new(user.Id, user.FullName, user.Email!, user.PhoneNumber, role, user.IsActive);

    private static string GeneratePassword() =>
        "Tmp!" + Convert.ToHexString(RandomNumberGenerator.GetBytes(8));
}
