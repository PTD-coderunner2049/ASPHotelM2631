namespace ASPHotelM2631.Domain.Entities;

public enum RoomStatus
{
    Available,
    Maintenance,
    Occupied,
    Dirty,
    Cleaning,
    // Kept for backward compatibility with databases created by the previous incident implementation.
    Incident,
}

public class Room
{
    public int Id { get; set; }
    public string RoomNumber { get; set; } = "";
    public int Floor { get; set; }
    public int RoomTypeId { get; set; }
    public int MaxGuests { get; set; }
    public RoomType RoomType { get; set; } = null!;
    public RoomStatus Status { get; set; } = RoomStatus.Available;
    public DateOnly? PreparationMarkedForDate { get; set; }
    public bool IsActive { get; set; } = true;
}
