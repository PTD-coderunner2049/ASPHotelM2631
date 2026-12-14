using ASPHotelM2631.Application.Common;
namespace ASPHotelM2631.Application.Admin.Services;

public sealed record ServiceRequest(string? Name, string? Description, decimal UnitPrice);
public sealed record ServiceDto(int ServiceId, string Name, string? Description, decimal UnitPrice, bool IsActive);
public sealed record ServiceStatusRequest(bool IsActive);
public interface IServiceAdminService { Task<IReadOnlyList<ServiceDto>> ListAsync(bool? active, string? name); Task<OpResult<ServiceDto>> GetAsync(int id); Task<OpResult<ServiceDto>> CreateAsync(ServiceRequest r); Task<OpResult<ServiceDto>> UpdateAsync(int id, ServiceRequest r); Task<OpResult<ServiceDto>> SetStatusAsync(int id, bool active); Task<OpResult<bool>> DeleteAsync(int id); Task<IReadOnlyList<ServiceDto>> ListActiveAsync(); }
public interface IServiceAdminStore { Task<IReadOnlyList<ServiceDto>> ListAsync(bool? active, string? name); Task<ServiceDto?> GetAsync(int id); Task<bool> NameExistsAsync(string name, int? excludingId = null); Task<OpResult<ServiceDto>> SaveAsync(int? id, ServiceRequest r); Task<OpResult<ServiceDto>> SetStatusAsync(int id, bool active); Task<OpResult<bool>> DeleteAsync(int id); }
