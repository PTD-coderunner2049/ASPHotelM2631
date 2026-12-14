using ASPHotelM2631.Application.Common;

namespace ASPHotelM2631.Application.Admin.Rooms;

public sealed record RoomRequest(string? RoomNumber, int Floor, int RoomTypeId);
public sealed record RoomDto(int Id, string RoomNumber, int Floor, int RoomTypeId, string RoomTypeName, string Status, bool IsActive);
public sealed record RoomStatusRequest(string? Status);
public sealed record RoomActiveRequest(bool IsActive);
