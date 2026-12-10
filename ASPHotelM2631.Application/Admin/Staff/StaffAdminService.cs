using ASPHotelM2631.Application.Common;
using ASPHotelM2631.Domain.Constants;
namespace ASPHotelM2631.Application.Admin.Staff;
public sealed class StaffAdminService(IStaffAdminStore store):IStaffAdminService
{
 public Task<IReadOnlyList<StaffDto>> ListAsync(string? r,bool? a,string? s)=>store.ListAsync(r,a,s); public async Task<OpResult<StaffDto>> GetAsync(string id)=>(await store.GetAsync(id)) is { } x?OpResult<StaffDto>.Ok(x):OpResult<StaffDto>.NotFound("Không tìm thấy tài khoản nhân viên.");
 public async Task<OpResult<TemporaryPasswordDto>> CreateAsync(StaffCreateRequest r){var e=Validate(r.FullName,r.Email,r.Role);return e is not null?OpResult<TemporaryPasswordDto>.Invalid(e):await store.CreateAsync(r with{FullName=r.FullName!.Trim(),Email=r.Email!.Trim(),Role=r.Role!.Trim()});}
 public async Task<OpResult<StaffDto>> UpdateAsync(string id,StaffUpdateRequest r){if(string.IsNullOrWhiteSpace(r.FullName))return OpResult<StaffDto>.Invalid("Họ tên là bắt buộc.");if(r.Email is not null)return OpResult<StaffDto>.Invalid("Email nhân viên không được thay đổi.");return await store.UpdateAsync(id,r with{FullName=r.FullName.Trim()});}
 public Task<OpResult<StaffDto>> ChangeRoleAsync(string id,string? role,string requester)=>id==requester?Task.FromResult(OpResult<StaffDto>.Conflict("Không thể thay đổi vai trò của chính tài khoản Admin.")):!IsStaffRole(role)?Task.FromResult(OpResult<StaffDto>.Invalid("Vai trò không hợp lệ.")):store.ChangeRoleAsync(id,role!);
 public Task<OpResult<TemporaryPasswordDto>> ResetPasswordAsync(string id)=>store.ResetPasswordAsync(id); public Task<OpResult<StaffDto>> SetStatusAsync(string id,bool a,string requester)=>id==requester&&!a?Task.FromResult(OpResult<StaffDto>.Conflict("Không thể vô hiệu hóa chính tài khoản Admin.")):store.SetStatusAsync(id,a); public Task<OpResult<bool>> DeleteAsync(string id)=>store.DeleteAsync(id);
 private static bool IsStaffRole(string? r)=>r is RoleNames.Receptionist or RoleNames.Housekeeping or RoleNames.Accountant or RoleNames.Manager;
 private static string? Validate(string? n,string? e,string? r)=>string.IsNullOrWhiteSpace(n)?"Họ tên là bắt buộc.":string.IsNullOrWhiteSpace(e)||!e.Contains('@')?"Email không hợp lệ.":!IsStaffRole(r)?"Vai trò không hợp lệ.":null;
}
