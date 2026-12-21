using ASPHotelM2631.Application.Common;

namespace ASPHotelM2631.Application.Admin.Rooms;

public sealed record RoomRequest(string? RoomNumber, int Floor, int RoomTypeId, int MaxGuests, string? Status = null);
public sealed record RoomDto(int Id, string RoomNumber, int Floor, int RoomTypeId, string RoomTypeName, int MaxGuests, string Status, bool IsActive);
public sealed record RoomStatusRequest(string? Status);
public sealed record RoomActiveRequest(bool IsActive);
