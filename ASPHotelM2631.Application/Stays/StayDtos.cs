namespace ASPHotelM2631.Application.Stays;

public sealed record StayDto(
    string Code, string Status,
    string GuestName, string Phone, string? IdNumber, int GuestCount,
    int RoomTypeId, string RoomTypeName, int? RoomId, string? RoomNumber,
    DateOnly CheckIn, DateOnly CheckOut,
    decimal TotalAmount, decimal PaidAmount, decimal Balance,
    DateTime? ActualCheckIn, DateTime? ActualCheckOut,
    TimeOnly? CheckInTime = null, TimeOnly? CheckOutTime = null);

public sealed record GuestInfoRequest(string? FullName, string? Phone, string? IdNumber, int GuestCount);
public sealed record CheckInRequest(int? RoomId);                          // null: tự chọn phòng
public sealed record CheckOutRequest(decimal CollectedAmount, string? Method);
public sealed record ExtendStayRequest(DateOnly? NewCheckOut);
public sealed record ChangeRoomRequest(int RoomId);
