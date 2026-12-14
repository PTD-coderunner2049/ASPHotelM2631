using ASPHotelM2631.Application.Common;
namespace ASPHotelM2631.Application.Admin.Services;

public sealed class ServiceAdminService(IServiceAdminStore store) : IServiceAdminService
{
    public Task<IReadOnlyList<ServiceDto>> ListAsync(bool? a, string? n) => store.ListAsync(a, n); public Task<IReadOnlyList<ServiceDto>> ListActiveAsync() => store.ListAsync(true, null);
    public async Task<OpResult<ServiceDto>> GetAsync(int id) => (await store.GetAsync(id)) is { } x ? OpResult<ServiceDto>.Ok(x) : OpResult<ServiceDto>.NotFound("Không tìm thấy dịch vụ.");
    public Task<OpResult<ServiceDto>> CreateAsync(ServiceRequest r) => SaveAsync(null, r); public Task<OpResult<ServiceDto>> UpdateAsync(int id, ServiceRequest r) => SaveAsync(id, r);
    private async Task<OpResult<ServiceDto>> SaveAsync(int? id, ServiceRequest r) { if (string.IsNullOrWhiteSpace(r.Name)) return OpResult<ServiceDto>.Invalid("Tên dịch vụ là bắt buộc."); if (r.UnitPrice < 0) return OpResult<ServiceDto>.Invalid("Đơn giá không được âm."); var n = r.Name.Trim(); if (await store.NameExistsAsync(n, id)) return OpResult<ServiceDto>.Conflict("Tên dịch vụ đã tồn tại."); return await store.SaveAsync(id, r with { Name = n }); }
    public Task<OpResult<ServiceDto>> SetStatusAsync(int id, bool a) => store.SetStatusAsync(id, a); public Task<OpResult<bool>> DeleteAsync(int id) => store.DeleteAsync(id);
}
