using ASPHotelM2631.Application.Common;

namespace ASPHotelM2631.Application.Admin.Users;

public sealed class UserAdminService(IUserAdminStore store) : IUserAdminService
{
    public Task<IReadOnlyList<UserAdminDto>> ListAsync(bool? active, string? search) => store.ListAsync(active, search);
    public async Task<OpResult<UserAdminDto>> GetAsync(string id) =>
        (await store.GetAsync(id)) is { } user ? OpResult<UserAdminDto>.Ok(user) : OpResult<UserAdminDto>.NotFound("Không tìm thấy tài khoản người dùng.");

    public Task<OpResult<UserAdminDto>> UpdateAsync(string id, UserAdminUpdateRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.FullName)) return Task.FromResult(OpResult<UserAdminDto>.Invalid("Họ tên là bắt buộc."));
        if (string.IsNullOrWhiteSpace(request.Email) || !request.Email.Contains('@')) return Task.FromResult(OpResult<UserAdminDto>.Invalid("Email không hợp lệ."));
        return store.UpdateAsync(id, request with { FullName = request.FullName.Trim(), Email = request.Email.Trim() });
    }

    public Task<OpResult<UserAdminPasswordDto>> ResetPasswordAsync(string id) => store.ResetPasswordAsync(id);
    public Task<OpResult<UserAdminDto>> SetStatusAsync(string id, bool active, string requesterId) =>
        id == requesterId && !active ? Task.FromResult(OpResult<UserAdminDto>.Conflict("Không thể vô hiệu hóa chính tài khoản Admin.")) : store.SetStatusAsync(id, active);
}
