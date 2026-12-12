namespace ASPHotelM2631.Application.Payments;

public sealed class PaymentService(IPaymentStore store, IPaymentGateway gateway, IBookingEmailSender emails) : IPaymentService
{
    public async Task<StartOutcome> StartAsync(string userId, string bookingCode)
    {
        var nowUtc = DateTime.UtcNow;
        var (code, pending, error) = await store.CreatePendingAsync(userId, bookingCode, nowUtc);
        if (code != StartCode.Ok || pending is null)
            return new StartOutcome(code, Error: error);

        CheckoutInfo checkout;
        try
        {
            checkout = await gateway.CreateCheckoutAsync(
                pending.TxnRef,
                pending.Amount,
                $"Booking {pending.BookingCode}",
                nowUtc);
        }
        catch
        {
            await store.FailPendingAsync(pending.TxnRef);
            throw;
        }

        return new StartOutcome(
            StartCode.Ok,
            new PaymentLinkDto(checkout.Url, pending.TxnRef, checkout.ExpiresAtUtc));
    }

    public Task<IReadOnlyList<PaymentDto>?> ListAsync(string userId, string bookingCode) =>
        store.ListAsync(userId, bookingCode);

public async Task<PaymentResultDto?> HandleReturnAsync(string sessionId)
{
    var result = await gateway.GetResultAsync(sessionId);
    if (result is null) return null;

    var applied = await store.ApplyAsync(result, DateTime.UtcNow);
    if (applied is ApplyCode.InvalidAmount or ApplyCode.NotFound) return null;
    var dto = await store.GetResultAsync(result.TxnRef);

    // Handled chỉ xảy ra một lần, nên F5 trang return không gửi lại mail
    if (applied == ApplyCode.Handled
        && dto is { PaymentStatus: "Succeeded", BookingStatus: "Confirmed" })
    {
        var info = await store.GetConfirmationAsync(result.TxnRef);
        if (info is not null) await emails.SendConfirmationAsync(info);
    }

    return dto;
}
}
