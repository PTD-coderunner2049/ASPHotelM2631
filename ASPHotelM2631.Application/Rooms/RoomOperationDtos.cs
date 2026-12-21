namespace ASPHotelM2631.Application.Rooms;

public sealed record RoomBoardItem(
    int RoomId, string RoomNumber, int Floor, string RoomTypeName, string Status,
    string? CurrentBookingCode, DateOnly? CheckOutDate,
    bool ArrivingToday, int OpenIncidents,
    TimeOnly? ArrivalTime = null, TimeOnly? DepartureTime = null);

public sealed record RoomStatusDto(int RoomId, string RoomNumber, string Status);
public sealed record RoomOperationDetailDto(
    int RoomId, string RoomNumber, string Status,
    IReadOnlyList<RoomUpcomingBookingDto> Upcoming);
public sealed record RoomUpcomingBookingDto(string BookingCode);
public sealed record UpdateRoomStatusRequest(string? Status);

public sealed record ReportIncidentRequest(string? Description, bool BlocksRoom, string? Category = null);
public sealed record ResolveIncidentRequest(string? Resolution);

public sealed record IncidentDto(
    int Id, int RoomId, string RoomNumber, string? Description, bool BlocksRoom,
    DateTime CreatedAt, DateTime? ResolvedAt, string? Resolution, string Category);
