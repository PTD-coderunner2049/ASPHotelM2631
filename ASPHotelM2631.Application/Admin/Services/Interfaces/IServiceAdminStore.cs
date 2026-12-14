using ASPHotelM2631.Application.Common;

namespace ASPHotelM2631.Application.Admin.Services;

public interface IServiceAdminStore
{
    Task<IReadOnlyList<ServiceDto>> ListAsync(bool? active, string? name);
    Task<ServiceDto?> GetAsync(int id);
    Task<bool> NameExistsAsync(string name, int? excludingId = null);
    Task<OpResult<ServiceDto>> SaveAsync(int? id, ServiceRequest r);
    Task<OpResult<ServiceDto>> SetStatusAsync(int id, bool active);
    Task<OpResult<bool>> DeleteAsync(int id);
}
