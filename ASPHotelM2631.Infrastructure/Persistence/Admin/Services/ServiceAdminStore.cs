using ASPHotelM2631.Application.Admin.Services; using ASPHotelM2631.Application.Common; using Microsoft.EntityFrameworkCore;
namespace ASPHotelM2631.Infrastructure.Persistence.Admin.Services;
public sealed class ServiceAdminStore(AppDbContext db):IServiceAdminStore
{
 public Task<IReadOnlyList<ServiceDto>> ListAsync(bool? a,string? n)=>db.Services.AsNoTracking().Where(x=>(!a.HasValue||x.IsActive==a)&&(string.IsNullOrWhiteSpace(n)||x.Name.Contains(n))).OrderBy(x=>x.Name).Select(x=>new ServiceDto(x.ServiceId,x.Name,x.Description,x.UnitPrice,x.IsActive)).ToListAsync().ContinueWith(x=>(IReadOnlyList<ServiceDto>)x.Result);
 public Task<ServiceDto?> GetAsync(int id)=>db.Services.AsNoTracking().Where(x=>x.ServiceId==id).Select(x=>new ServiceDto(x.ServiceId,x.Name,x.Description,x.UnitPrice,x.IsActive)).SingleOrDefaultAsync();
 public Task<bool> NameExistsAsync(string n,int? id=null)=>db.Services.AnyAsync(x=>x.Name.ToLower()==n.ToLower()&&(!id.HasValue||x.ServiceId!=id));
 public async Task<OpResult<ServiceDto>> SaveAsync(int? id,ServiceRequest r){var x=id.HasValue?await db.Services.FindAsync(id):new Domain.Entities.Service();if(x is null)return OpResult<ServiceDto>.NotFound("Không tìm thấy dịch vụ.");x.Name=r.Name!.Trim();x.Description=r.Description?.Trim();x.UnitPrice=r.UnitPrice;if(!id.HasValue)db.Services.Add(x);await db.SaveChangesAsync();return OpResult<ServiceDto>.Ok((await GetAsync(x.ServiceId))!);}
 public async Task<OpResult<ServiceDto>> SetStatusAsync(int id,bool a){var x=await db.Services.FindAsync(id);if(x is null)return OpResult<ServiceDto>.NotFound("Không tìm thấy dịch vụ.");x.IsActive=a;await db.SaveChangesAsync();return OpResult<ServiceDto>.Ok((await GetAsync(id))!);}
 public async Task<OpResult<bool>> DeleteAsync(int id){var x=await db.Services.FindAsync(id);if(x is null)return OpResult<bool>.NotFound("Không tìm thấy dịch vụ.");if(await db.ServiceUsages.AnyAsync(u=>u.ServiceId==id))return OpResult<bool>.Conflict("Dịch vụ đã có dữ liệu, hãy vô hiệu hóa thay vì xóa.");db.Services.Remove(x);await db.SaveChangesAsync();return OpResult<bool>.Ok(true);}
}
