using ASPHotelM2631.Application.Common;
using ASPHotelM2631.Domain.Entities;

namespace ASPHotelM2631.Application.Admin.Rooms;

public sealed class RoomAdminService(IRoomAdminStore store) : IRoomAdminService
{
    public Task<IReadOnlyList<RoomDto>> ListAsync(int? f, int? t, string? s, bool? a) => store.ListAsync(f, t, s, a);
    public async Task<OpResult<RoomDto>> GetAsync(int id) => (await store.GetAsync(id)) is { } x ? OpResult<RoomDto>.Ok(x) : OpResult<RoomDto>.NotFound("Không tìm thấy phòng.");
    public Task<OpResult<RoomDto>> CreateAsync(RoomRequest r) => SaveAsync(null, r);
    public Task<OpResult<RoomDto>> UpdateAsync(int id, RoomRequest r) => SaveAsync(id, r);
    private async Task<OpResult<RoomDto>> SaveAsync(int? id, RoomRequest r) { if (string.IsNullOrWhiteSpace(r.RoomNumber)) return OpResult<RoomDto>.Invalid("Số phòng là bắt buộc."); if (r.Floor < 0) return OpResult<RoomDto>.Invalid("Tầng phải lớn hơn hoặc bằng 0."); if (r.RoomTypeId < 1) return OpResult<RoomDto>.Invalid("Loại phòng không hợp lệ."); if (r.Status is not null && !Enum.TryParse<RoomStatus>(r.Status, out _)) return OpResult<RoomDto>.Invalid("Trạng thái phòng không hợp lệ."); var n = r.RoomNumber.Trim(); if (await store.NumberExistsAsync(n, id)) return OpResult<RoomDto>.Conflict("Số phòng đã tồn tại."); if (!await store.ActiveRoomTypeAsync(r.RoomTypeId)) return OpResult<RoomDto>.Invalid("Loại phòng không tồn tại hoặc đang bị vô hiệu hóa."); return await store.SaveAsync(id, r with { RoomNumber = n }); }
    public Task<OpResult<RoomDto>> SetStatusAsync(int id, string? s) => s is nameof(RoomStatus.Available) or nameof(RoomStatus.Dirty) or nameof(RoomStatus.Cleaning) or nameof(RoomStatus.Occupied) or nameof(RoomStatus.Maintenance) ? store.SetStatusAsync(id, s) : Task.FromResult(OpResult<RoomDto>.Invalid("Trạng thái phòng không hợp lệ."));
    public Task<OpResult<RoomDto>> SetActiveAsync(int id, bool a) => store.SetActiveAsync(id, a);
    public Task<OpResult<bool>> DeleteAsync(int id) => store.DeleteAsync(id);
}
