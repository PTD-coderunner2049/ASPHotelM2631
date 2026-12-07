namespace ASPHotelM2631.Application.Payments;

public sealed record BookingConfirmation(
    string Email, string BookingCode, string CheckIn, string CheckOut, decimal TotalAmount);

public interface IBookingEmailSender
{
    Task SendConfirmationAsync(BookingConfirmation booking);
}