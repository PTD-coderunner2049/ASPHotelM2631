namespace ASPHotelM2631.Web.Controllers.Accounting;

public sealed record AdjustmentRequest(decimal RoomAmount, string Reason);
public sealed record UsageRequest(int ServiceId, int Quantity);
public sealed record ManualPaymentRequest(decimal Amount, string Method, Guid Reference);
