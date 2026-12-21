namespace ASPHotelM2631.Application.Payments;

public sealed class PaymentService(IPaymentStore store, IPaymentGateway gateway, IBookingEmailSender emails) : IPaymentService
{
    public async Task<StartOutcome> StartAsync(string userId, string bookingCode)
    {
        var nowUtc = DateTime.UtcNow;
        // F441: store trước tiên kiểm tra quyền sở hữu và trạng thái Held, rồi tạo
        // Payment Pending với TxnRef duy nhất. TxnRef dùng để nối DB với Stripe.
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
            // Nếu Stripe không tạo được Checkout, đổi Pending -> Failed để request mới
            // có thể thử lại; lỗi vẫn được ném lên HTTP middleware xử lý.
            await store.FailPendingAsync(pending.TxnRef);
            throw;
        }

        return new StartOutcome(
            StartCode.Ok,
            new PaymentLinkDto(checkout.Url, pending.TxnRef, checkout.ExpiresAtUtc));
    }

    // Store kiểm tra chủ booking trước khi trả lịch sử giao dịch.
    public Task<IReadOnlyList<PaymentDto>?> ListAsync(string userId, string bookingCode) =>
        store.ListAsync(userId, bookingCode);

public async Task<PaymentResultDto?> HandleReturnAsync(string sessionId)
{
    // F442: session_id từ URL chỉ là khóa tra cứu. Hỏi Stripe để lấy kết quả thật;
    // không dùng một tham số success/status do trình duyệt tự cung cấp.
    var result = await gateway.GetResultAsync(sessionId);
    if (result is null) return null;

    // ApplyAsync ghi Payment đúng một lần. Nếu hold đã hết hạn, store kiểm tra lại
    // công suất; đã thu tiền nhưng hết phòng sẽ thành PaidNeedsRefund để đối soát.
    var applied = await store.ApplyAsync(result, DateTime.UtcNow);
    if (applied is ApplyCode.InvalidAmount or ApplyCode.NotFound) return null;
    var dto = await store.GetResultAsync(result.TxnRef);

    // F451-F453: chỉ lần đầu xử lý thành công mới đọc email/kỳ ở và gửi xác nhận.
    // Truy cập lại URL return không gửi thêm email vì kết quả là AlreadyProcessed.
    if (applied == ApplyCode.Handled
        && dto is { PaymentStatus: "Succeeded", BookingStatus: "Confirmed" })
    {
        var info = await store.GetConfirmationAsync(result.TxnRef);
        if (info is not null) await emails.SendConfirmationAsync(info);
    }

    return dto;
}
}
