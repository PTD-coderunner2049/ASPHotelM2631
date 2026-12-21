using ASPHotelM2631.Application.Common;

namespace ASPHotelM2631.Application.Admin.Users;

public sealed record UserAdminDto(string Id, string FullName, string Email, string? PhoneNumber, bool IsActive);
public sealed record UserAdminUpdateRequest(string? FullName, string? Email, string? PhoneNumber);
public sealed record UserAdminStatusRequest(bool IsActive);
public sealed record UserAdminPasswordDto(UserAdminDto User, string TemporaryPassword);

public interface IUserAdminService
{
    Task<IReadOnlyList<UserAdminDto>> ListAsync(bool? active, string? search);
    Task<OpResult<UserAdminDto>> GetAsync(string id);
    Task<OpResult<UserAdminDto>> UpdateAsync(string id, UserAdminUpdateRequest request);
    Task<OpResult<UserAdminPasswordDto>> ResetPasswordAsync(string id);
    Task<OpResult<UserAdminDto>> SetStatusAsync(string id, bool active, string requesterId);
}
