using ASPHotelM2631.Application.Common;

namespace ASPHotelM2631.Application.Admin.RoomTypes;

public interface IRoomTypeAdminService
{
    Task<IReadOnlyList<RoomTypeDto>> ListAsync(bool? isActive);
    Task<OpResult<RoomTypeDto>> GetAsync(int id);
    Task<OpResult<RoomTypeDto>> CreateAsync(RoomTypeRequest request);
    Task<OpResult<RoomTypeDto>> UpdateAsync(int id, RoomTypeRequest request);
    Task<OpResult<RoomTypeDto>> SetStatusAsync(int id, bool isActive);
    Task<OpResult<bool>> DeleteAsync(int id);
}
