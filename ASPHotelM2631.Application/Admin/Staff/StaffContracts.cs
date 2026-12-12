using ASPHotelM2631.Application.Common;

namespace ASPHotelM2631.Application.Admin.Staff;

public sealed record StaffDto(
    string Id, string FullName, string Email, string? Phone, string Role, bool IsActive);

public sealed record StaffCreateRequest(
    string? FullName, string? Email, string? Phone, string? Role);

public sealed record StaffUpdateRequest(
    string? FullName, string? Phone, string? Email);

public sealed record StaffRoleRequest(string? Role);
public sealed record StaffStatusRequest(bool IsActive);
public sealed record TemporaryPasswordDto(StaffDto Staff, string TemporaryPassword);

public interface IStaffAdminService
{
    Task<IReadOnlyList<StaffDto>> ListAsync(string? role, bool? active, string? search);
    Task<OpResult<StaffDto>> GetAsync(string id);
    Task<OpResult<TemporaryPasswordDto>> CreateAsync(StaffCreateRequest request);
    Task<OpResult<StaffDto>> UpdateAsync(string id, StaffUpdateRequest request);
    Task<OpResult<StaffDto>> ChangeRoleAsync(string id, string? role, string requesterId);
    Task<OpResult<TemporaryPasswordDto>> ResetPasswordAsync(string id);
    Task<OpResult<StaffDto>> SetStatusAsync(string id, bool active, string requesterId);
    Task<OpResult<bool>> DeleteAsync(string id);
}

public interface IStaffAdminStore
{
    Task<IReadOnlyList<StaffDto>> ListAsync(string? role, bool? active, string? search);
    Task<StaffDto?> GetAsync(string id);
    Task<OpResult<TemporaryPasswordDto>> CreateAsync(StaffCreateRequest request);
    Task<OpResult<StaffDto>> UpdateAsync(string id, StaffUpdateRequest request);
    Task<OpResult<StaffDto>> ChangeRoleAsync(string id, string role);
    Task<OpResult<TemporaryPasswordDto>> ResetPasswordAsync(string id);
    Task<OpResult<StaffDto>> SetStatusAsync(string id, bool active);
    Task<OpResult<bool>> DeleteAsync(string id);
}
