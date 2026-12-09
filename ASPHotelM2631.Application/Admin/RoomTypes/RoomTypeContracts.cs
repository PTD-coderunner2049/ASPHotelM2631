using ASPHotelM2631.Application.Common;

namespace ASPHotelM2631.Application.Admin.RoomTypes;

public sealed record RoomTypeRequest(string? Name, string? Description, IReadOnlyList<string>? Amenities, string? ImageUrl, int MaxGuests, decimal BasePrice);
public sealed record RoomTypeDto(int Id, string Name, string? Description, IReadOnlyList<string> Amenities, string? ImageUrl, int MaxGuests, decimal BasePrice, bool IsActive);
public sealed record RoomTypeStatusRequest(bool IsActive);

public interface IRoomTypeAdminService
{
    Task<IReadOnlyList<RoomTypeDto>> ListAsync(bool? isActive);
    Task<OpResult<RoomTypeDto>> GetAsync(int id);
    Task<OpResult<RoomTypeDto>> CreateAsync(RoomTypeRequest request);
    Task<OpResult<RoomTypeDto>> UpdateAsync(int id, RoomTypeRequest request);
    Task<OpResult<RoomTypeDto>> SetStatusAsync(int id, bool isActive);
    Task<OpResult<bool>> DeleteAsync(int id);
}

public interface IRoomTypeAdminStore
{
    Task<IReadOnlyList<RoomTypeDto>> ListAsync(bool? isActive);
    Task<RoomTypeDto?> GetAsync(int id);
    Task<bool> NameExistsAsync(string name, int? excludingId = null);
    Task<OpResult<RoomTypeDto>> SaveAsync(int? id, RoomTypeRequest request);
    Task<OpResult<RoomTypeDto>> SetStatusAsync(int id, bool isActive);
    Task<OpResult<bool>> DeleteAsync(int id);
}
