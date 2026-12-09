namespace ASPHotelM2631.Domain.Entities;

public sealed class SeasonalRate
{
    public int Id { get; set; }
    public int RoomTypeId { get; set; }
    public DateOnly Start { get; set; }
    public DateOnly End { get; set; }
    public decimal NightlyRate { get; set; }
}
