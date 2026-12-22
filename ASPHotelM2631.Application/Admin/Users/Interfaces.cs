using ASPHotelM2631.Application.Common;

namespace ASPHotelM2631.Application.Admin.Users;

public interface IUserAdminStore
{
    Task<IReadOnlyList<UserAdminDto>> ListAsync(bool? active, string? search);
    Task<UserAdminDto?> GetAsync(string id);
    Task<OpResult<UserAdminDto>> UpdateAsync(string id, UserAdminUpdateRequest request);
    Task<OpResult<UserAdminPasswordDto>> ResetPasswordAsync(string id);
    Task<OpResult<UserAdminDto>> SetStatusAsync(string id, bool active);
}
