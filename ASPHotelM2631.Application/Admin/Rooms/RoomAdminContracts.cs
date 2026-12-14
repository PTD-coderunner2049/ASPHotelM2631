using ASPHotelM2631.Application.Common;

namespace ASPHotelM2631.Application.Admin.Rooms;

public sealed record RoomRequest(string? RoomNumber, int Floor, int RoomTypeId);
public sealed record RoomDto(int Id, string RoomNumber, int Floor, int RoomTypeId, string RoomTypeName, string Status, bool IsActive);
public sealed record RoomStatusRequest(string? Status);
public sealed record RoomActiveRequest(bool IsActive);
public interface IRoomAdminService { Task<IReadOnlyList<RoomDto>> ListAsync(int? floor, int? roomTypeId, string? status, bool? active); Task<OpResult<RoomDto>> GetAsync(int id); Task<OpResult<RoomDto>> CreateAsync(RoomRequest r); Task<OpResult<RoomDto>> UpdateAsync(int id, RoomRequest r); Task<OpResult<RoomDto>> SetStatusAsync(int id, string? status); Task<OpResult<RoomDto>> SetActiveAsync(int id, bool active); Task<OpResult<bool>> DeleteAsync(int id); }
public interface IRoomAdminStore { Task<IReadOnlyList<RoomDto>> ListAsync(int? floor, int? type, string? status, bool? active); Task<RoomDto?> GetAsync(int id); Task<bool> NumberExistsAsync(string n, int? excludingId = null); Task<bool> ActiveRoomTypeAsync(int id); Task<OpResult<RoomDto>> SaveAsync(int? id, RoomRequest r); Task<OpResult<RoomDto>> SetStatusAsync(int id, string status); Task<OpResult<RoomDto>> SetActiveAsync(int id, bool active); Task<OpResult<bool>> DeleteAsync(int id); }
