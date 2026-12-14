using ASPHotelM2631.Application.Common;

namespace ASPHotelM2631.Application.Admin.Rooms;

public interface IRoomAdminService
{
    Task<IReadOnlyList<RoomDto>> ListAsync(int? floor, int? roomTypeId, string? status, bool? active);
    Task<OpResult<RoomDto>> GetAsync(int id);
    Task<OpResult<RoomDto>> CreateAsync(RoomRequest r);
    Task<OpResult<RoomDto>> UpdateAsync(int id, RoomRequest r);
    Task<OpResult<RoomDto>> SetStatusAsync(int id, string? status);
    Task<OpResult<RoomDto>> SetActiveAsync(int id, bool active);
    Task<OpResult<bool>> DeleteAsync(int id);
}
