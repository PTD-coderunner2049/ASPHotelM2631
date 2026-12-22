using ASPHotelM2631.Application.Common;
using ASPHotelM2631.Domain.Constants;

namespace ASPHotelM2631.Application.Admin.Staff;

public sealed class StaffAdminService(IStaffAdminStore store) : IStaffAdminService
{
    public Task<IReadOnlyList<StaffDto>> ListAsync(string? role, bool? active, string? search) =>
        store.ListAsync(role, active, search);

    public async Task<OpResult<StaffDto>> GetAsync(string id) =>
        (await store.GetAsync(id)) is { } staff
            ? OpResult<StaffDto>.Ok(staff)
            : OpResult<StaffDto>.NotFound("Không tìm thấy tài khoản nhân viên.");

    public Task<OpResult<TemporaryPasswordDto>> CreateAsync(StaffCreateRequest request)
    {
        var error = Validate(request.FullName, request.Email, request.Role);
        return error is not null
            ? Task.FromResult(OpResult<TemporaryPasswordDto>.Invalid(error))
            : store.CreateAsync(request with
            {
                FullName = request.FullName!.Trim(),
                Email = request.Email!.Trim(),
                Role = request.Role!.Trim()
            });
    }

    public Task<OpResult<StaffDto>> UpdateAsync(string id, StaffUpdateRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.FullName))
            return Task.FromResult(OpResult<StaffDto>.Invalid("Họ tên là bắt buộc."));
        if (request.Email is not null)
            return Task.FromResult(OpResult<StaffDto>.Invalid("Email nhân viên không được thay đổi."));
        return store.UpdateAsync(id, request with { FullName = request.FullName.Trim() });
    }

    public Task<OpResult<StaffDto>> ChangeRoleAsync(string id, string? role, string requester) =>
        id == requester
            ? Task.FromResult(OpResult<StaffDto>.Conflict("Không thể thay đổi vai trò của chính tài khoản Admin."))
            : !IsStaffRole(role)
                ? Task.FromResult(OpResult<StaffDto>.Invalid("Vai trò không hợp lệ."))
                : store.ChangeRoleAsync(id, role!);

    public Task<OpResult<TemporaryPasswordDto>> ResetPasswordAsync(string id) =>
        store.ResetPasswordAsync(id);

    public Task<OpResult<StaffDto>> SetStatusAsync(string id, bool active, string requester) =>
        id == requester && !active
            ? Task.FromResult(OpResult<StaffDto>.Conflict("Không thể vô hiệu hóa chính tài khoản Admin."))
            : store.SetStatusAsync(id, active);

    public Task<OpResult<bool>> DeleteAsync(string id) => store.DeleteAsync(id);

    private static bool IsStaffRole(string? role) =>
        role is RoleNames.Receptionist or RoleNames.Housekeeping or RoleNames.Accountant or RoleNames.Manager;

    private static string? Validate(string? name, string? email, string? role) =>
        string.IsNullOrWhiteSpace(name) ? "Họ tên là bắt buộc."
        : string.IsNullOrWhiteSpace(email) || !email.Contains('@') ? "Email không hợp lệ."
        : !IsStaffRole(role) ? "Vai trò không hợp lệ."
        : null;
}
