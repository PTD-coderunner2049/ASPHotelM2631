using ASPHotelM2631.Application.Common;

namespace ASPHotelM2631.Application.Admin.RoomTypes;

public sealed record RoomTypeRequest(string? Name, string? Description, IReadOnlyList<string>? Amenities, string? ImageUrl, int MaxGuests, decimal BasePrice);
public sealed record RoomTypeDto(int Id, string Name, string? Description, IReadOnlyList<string> Amenities, string? ImageUrl, int MaxGuests, decimal BasePrice, bool IsActive);
public sealed record RoomTypeStatusRequest(bool IsActive);
