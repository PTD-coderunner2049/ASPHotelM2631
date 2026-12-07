namespace ASPHotelM2631.Domain.Entities;

public class AuditLog
{
    public int AuditLogId { get; set; }
    public string? UserId { get; set; } // null = system action or user since deleted
    public string Action { get; set; } = ""; // e.g. Booking.Cancel
    public string EntityName { get; set; } = ""; // e.g. Booking
    public string EntityId { get; set; } = "";
    public string? OldValues { get; set; } // JSON
    public string? NewValues { get; set; } // JSON
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
