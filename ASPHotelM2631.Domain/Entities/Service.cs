namespace ASPHotelM2631.Domain.Entities;

public class Service
{
    public int ServiceId { get; set; }
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public decimal UnitPrice { get; set; } // VND, current price; ServiceUsage snapshots it
    public bool IsActive { get; set; } = true;
}
