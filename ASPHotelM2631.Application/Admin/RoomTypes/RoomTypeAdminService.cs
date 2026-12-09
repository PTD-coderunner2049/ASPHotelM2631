using ASPHotelM2631.Application.Common;

namespace ASPHotelM2631.Application.Admin.RoomTypes;

public sealed class RoomTypeAdminService(IRoomTypeAdminStore store) : IRoomTypeAdminService
{
    public Task<IReadOnlyList<RoomTypeDto>> ListAsync(bool? active) => store.ListAsync(active);
    public async Task<OpResult<RoomTypeDto>> GetAsync(int id) => (await store.GetAsync(id)) is { } x ? OpResult<RoomTypeDto>.Ok(x) : OpResult<RoomTypeDto>.NotFound("Không tìm thấy loại phòng.");
    public Task<OpResult<RoomTypeDto>> CreateAsync(RoomTypeRequest r) => SaveAsync(null, r);
    public Task<OpResult<RoomTypeDto>> UpdateAsync(int id, RoomTypeRequest r) => SaveAsync(id, r);
    private async Task<OpResult<RoomTypeDto>> SaveAsync(int? id, RoomTypeRequest r)
    {
        if (string.IsNullOrWhiteSpace(r.Name)) return OpResult<RoomTypeDto>.Invalid("Tên loại phòng là bắt buộc.");
        if (r.MaxGuests < 1) return OpResult<RoomTypeDto>.Invalid("Số khách tối đa phải từ 1.");
        if (r.BasePrice <= 0) return OpResult<RoomTypeDto>.Invalid("Giá cơ bản phải lớn hơn 0.");
        var name = r.Name.Trim();
        if (await store.NameExistsAsync(name, id)) return OpResult<RoomTypeDto>.Conflict("Tên loại phòng đã tồn tại.");
        return await store.SaveAsync(id, r with { Name = name });
    }
    public Task<OpResult<RoomTypeDto>> SetStatusAsync(int id, bool active) => store.SetStatusAsync(id, active);
    public Task<OpResult<bool>> DeleteAsync(int id) => store.DeleteAsync(id);
}
