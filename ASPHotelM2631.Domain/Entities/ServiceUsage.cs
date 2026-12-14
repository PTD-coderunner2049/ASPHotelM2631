namespace ASPHotelM2631.Domain.Entities;

public class ServiceUsage
{
    public int ServiceUsageId { get; set; }
    public int BookingId { get; set; }
    public Booking Booking { get; set; } = null!;
    // The room at the time of use, which may differ from the booking's current room.
    public int? RoomId { get; set; }
    public Room? Room { get; set; }
    public int ServiceId { get; set; }
    public Service Service { get; set; } = null!;
    public int Quantity { get; set; } = 1;
    public decimal UnitPrice { get; set; } // snapshot of Service.UnitPrice at the time of use
    public DateTime UsedAt { get; set; } = DateTime.UtcNow;
    public bool IsVoided { get; set; } // voided lines stay for audit but are not billed
}
