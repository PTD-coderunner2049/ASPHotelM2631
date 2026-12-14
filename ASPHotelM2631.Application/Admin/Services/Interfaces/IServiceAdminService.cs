using ASPHotelM2631.Application.Common;

namespace ASPHotelM2631.Application.Admin.Services;

public interface IServiceAdminService
{
    Task<IReadOnlyList<ServiceDto>> ListAsync(bool? active, string? name);
    Task<OpResult<ServiceDto>> GetAsync(int id);
    Task<OpResult<ServiceDto>> CreateAsync(ServiceRequest r);
    Task<OpResult<ServiceDto>> UpdateAsync(int id, ServiceRequest r);
    Task<OpResult<ServiceDto>> SetStatusAsync(int id, bool active);
    Task<OpResult<bool>> DeleteAsync(int id);
    Task<IReadOnlyList<ServiceDto>> ListActiveAsync();
}
