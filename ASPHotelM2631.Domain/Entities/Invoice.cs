namespace ASPHotelM2631.Domain.Entities;

public enum InvoiceStatus { Issued, Paid, Void }

public class Invoice
{
    public int InvoiceId { get; set; }
    public int BookingId { get; set; } // unique: at most one invoice per booking
    public Booking Booking { get; set; } = null!;
    public decimal RoomAmount { get; set; }
    public decimal ServiceAmount { get; set; }
    public decimal TotalAmount { get; set; }
    public InvoiceStatus Status { get; set; } = InvoiceStatus.Issued;
    public DateTime IssuedAt { get; set; } = DateTime.UtcNow;
}
