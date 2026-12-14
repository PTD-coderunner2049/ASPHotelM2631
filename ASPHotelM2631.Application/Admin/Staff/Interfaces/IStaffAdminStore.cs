using ASPHotelM2631.Application.Common;

namespace ASPHotelM2631.Application.Admin.Staff;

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
