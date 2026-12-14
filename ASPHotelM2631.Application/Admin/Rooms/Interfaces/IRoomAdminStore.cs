using ASPHotelM2631.Application.Common;

namespace ASPHotelM2631.Application.Admin.Rooms;

public interface IRoomAdminStore
{
    Task<IReadOnlyList<RoomDto>> ListAsync(int? floor, int? type, string? status, bool? active);
    Task<RoomDto?> GetAsync(int id);
    Task<bool> NumberExistsAsync(string n, int? excludingId = null);
    Task<bool> ActiveRoomTypeAsync(int id);
    Task<OpResult<RoomDto>> SaveAsync(int? id, RoomRequest r);
    Task<OpResult<RoomDto>> SetStatusAsync(int id, string status);
    Task<OpResult<RoomDto>> SetActiveAsync(int id, bool active);
    Task<OpResult<bool>> DeleteAsync(int id);
}
