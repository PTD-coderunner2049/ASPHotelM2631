namespace ASPHotelM2631.Domain.Entities;

public class RoomIncident
{
    public int Id { get; set; }
    public int RoomId { get; set; }
    public Room Room { get; set; } = null!;
    public string Category { get; set; } = "Khác";
    public string? Description { get; set; }
    public bool BlocksRoom { get; set; }          // true: phòng chuyển sang bảo trì
    public string ReportedByUserId { get; set; } = "";
    public DateTime CreatedAt { get; set; }
    public DateTime? ResolvedAt { get; set; }
    public string? Resolution { get; set; }
}
