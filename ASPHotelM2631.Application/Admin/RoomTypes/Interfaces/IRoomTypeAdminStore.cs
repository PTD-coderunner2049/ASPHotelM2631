using ASPHotelM2631.Application.Common;

namespace ASPHotelM2631.Application.Admin.RoomTypes;

public interface IRoomTypeAdminStore
{
    Task<IReadOnlyList<RoomTypeDto>> ListAsync(bool? isActive);
    Task<RoomTypeDto?> GetAsync(int id);
    Task<bool> NameExistsAsync(string name, int? excludingId = null);
    Task<OpResult<RoomTypeDto>> SaveAsync(int? id, RoomTypeRequest request);
    Task<OpResult<RoomTypeDto>> SetStatusAsync(int id, bool isActive);
    Task<OpResult<bool>> DeleteAsync(int id);
}
