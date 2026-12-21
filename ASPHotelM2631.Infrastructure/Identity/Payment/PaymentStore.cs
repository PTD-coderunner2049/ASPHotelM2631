using System.Data;
using ASPHotelM2631.Application.Payments;
using ASPHotelM2631.Domain.Entities;
using ASPHotelM2631.Infrastructure.Persistence.Rooms;
using Microsoft.EntityFrameworkCore;

namespace ASPHotelM2631.Infrastructure.Persistence.Payments;

public sealed class PaymentStore(AppDbContext db) : IPaymentStore
{
    public async Task<(StartCode Code, PendingPayment? Pending, string? Error)> CreatePendingAsync(
        string userId, string bookingCode, DateTime nowUtc)
    {
        // F441/F443: trước hết đối chiếu Booking.Code với Guest.UserId từ JWT.
        // Không thấy booking hoặc không phải chủ đều trả NotFound, không lộ dữ liệu người khác.
        var b = await db.Bookings.AsNoTracking()
            .Where(x => x.Code == bookingCode && db.Guests.Any(g => g.GuestId == x.GuestId && g.UserId == userId))
            .Select(x => new { x.Id, x.Status, x.HoldExpiresAt, x.TotalAmount })
            .FirstOrDefaultAsync();
        if (b is null) return (StartCode.NotFound, null, "Không tìm thấy đặt phòng.");

        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);

        // UPDLOCK trên Booking trong transaction: hai request thanh toán cùng booking
        // phải chạy lần lượt, tránh tạo hai Stripe Checkout đều còn khả năng thu tiền.
        await db.Database.SqlQuery<int>(
            $"SELECT BookingId AS Value FROM Bookings WITH (UPDLOCK, ROWLOCK) WHERE BookingId = {b.Id}")
            .SingleAsync();

        var currentBooking = await db.Bookings.AsNoTracking()
            .Where(x => x.Id == b.Id)
            .Select(x => new { x.Status, x.HoldExpiresAt, x.TotalAmount })
            .SingleAsync();

        // Chỉ Held còn trên 1 phút mới đủ thời gian đi đến Stripe Checkout.
        if (currentBooking.Status != BookingStatus.Held
            || currentBooking.HoldExpiresAt is null
            || currentBooking.HoldExpiresAt <= nowUtc.AddMinutes(1))
            return (StartCode.NotPayable, null,
                "Đặt phòng không ở trạng thái chờ thanh toán hoặc sắp hết hạn giữ chỗ.");

        // Chặn thanh toán trùng: Pending/Succeeded/PaidNeedsRefund đều cấm phiên mới.
        // Failed không cấm để khách có thể thử lại sau lỗi Stripe.
        var hasExistingPayment = await db.Payments.AnyAsync(p =>
            p.BookingId == b.Id
            && (p.Status == "Pending" || p.Status == "Succeeded" || p.Status == "PaidNeedsRefund"));
        if (hasExistingPayment)
            return (StartCode.NotPayable, null,
                "Đã tồn tại giao dịch thanh toán cho đặt phòng này.");

        // Payment ghi Pending vào DB trước khi gọi Stripe; TxnRef duy nhất sẽ thành
        // ClientReferenceId ở Stripe và giúp tìm lại đúng Payment lúc return.
        var payment = new Payment
        {
            BookingId = b.Id,
            Amount = currentBooking.TotalAmount,
            Method = "Card",
            TxnRef = $"{bookingCode}P{Guid.NewGuid():N}",
            Status = "Pending",
            CreatedAt = nowUtc
        };
        db.Payments.Add(payment);
        await db.SaveChangesAsync();
        await tx.CommitAsync();

        return (StartCode.Ok,
            new PendingPayment(bookingCode, payment.TxnRef, payment.Amount, currentBooking.HoldExpiresAt.Value), null);
    }

    // Nếu tạo checkout Stripe thất bại, chỉ đổi bản ghi còn Pending thành Failed.
    public async Task FailPendingAsync(string txnRef) =>
        await db.Payments
            .Where(payment => payment.TxnRef == txnRef && payment.Status == "Pending")
            .ExecuteUpdateAsync(update => update.SetProperty(payment => payment.Status, "Failed"));

    public async Task<ApplyCode> ApplyAsync(GatewayResult r, DateTime now)
    {
        // F442: GatewayResult đã được lấy trực tiếp từ Stripe. Tra TxnRef trong DB,
        // so số tiền VND và chỉ xử lý Payment còn Pending; request return lặp là an toàn.
        var pay = await db.Payments.AsNoTracking()
            .Where(p => p.TxnRef == r.TxnRef)
            .Select(p => new { p.PaymentId, p.BookingId, p.Amount, p.Status })
            .FirstOrDefaultAsync();
        if (pay is null) return ApplyCode.NotFound;
        if (pay.Amount != r.AmountVnd) return ApplyCode.InvalidAmount;
        if (pay.Status != "Pending") return ApplyCode.AlreadyProcessed;

        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);

        // UPDATE ... WHERE Status=Pending chỉ cho một request claim kết quả Stripe.
        // Cập nhật trạng thái, mã Stripe và PaidAt trong transaction trước khi xét Booking.
        var claimed = await db.Payments
            .Where(p => p.PaymentId == pay.PaymentId && p.Status == "Pending")
            .ExecuteUpdateAsync(s => s
                .SetProperty(p => p.Status, r.Success ? "Succeeded" : "Failed")
                .SetProperty(p => p.ResponseCode, r.ResponseCode)
                .SetProperty(p => p.GatewayRef, r.TransactionNo)
                .SetProperty(p => p.PaidAt, r.Success ? now : (DateTime?)null));
        if (claimed == 0) return ApplyCode.AlreadyProcessed;

        if (r.Success)
        {
            var b = await db.Bookings.AsNoTracking().Where(x => x.Id == pay.BookingId)
                .Select(x => new { x.RoomTypeId, x.Status, x.HoldExpiresAt, x.CheckInDate, x.CheckOutDate })
                .FirstAsync();

            // Khóa RoomType giống BookingStore để lượt thanh toán và lượt đặt mới
            // không cùng nhìn thấy một suất phòng cuối cùng.
            await db.Database.SqlQuery<int>(
                $"SELECT RoomTypeId AS Value FROM RoomTypes WITH (UPDLOCK, ROWLOCK) WHERE RoomTypeId = {b.RoomTypeId}")
                .ToListAsync();

            // Hold còn hạn: xác nhận. Hold hết hạn: đếm lại từng đêm; chỉ xác nhận
            // nếu vẫn còn công suất, vì khách có thể đã trả tiền sau khi hold hết hạn.
            var canConfirm = b.Status == BookingStatus.Held
                && (b.HoldExpiresAt > now
                    || await RoomAvailability.CountAsync(db, b.RoomTypeId, b.CheckInDate, b.CheckOutDate) > 0);

            // Đã thu tiền nhưng không còn phòng: Payment thành PaidNeedsRefund.
            // Không đánh dấu Booking Confirmed sai; kế toán có dữ liệu để hoàn/đối soát.
            if (canConfirm)
                await db.Bookings.Where(x => x.Id == pay.BookingId && x.Status == BookingStatus.Held)
                    .ExecuteUpdateAsync(s => s
                        .SetProperty(x => x.Status, BookingStatus.Confirmed)
                        .SetProperty(x => x.HoldExpiresAt, (DateTime?)null));
            else
                await db.Payments.Where(p => p.PaymentId == pay.PaymentId)
                    .ExecuteUpdateAsync(s => s.SetProperty(p => p.Status, "PaidNeedsRefund"));
        }

        await tx.CommitAsync();
        return ApplyCode.Handled;
    }

    // Kết quả sau Stripe lấy lại từ DB bằng TxnRef, không lấy trạng thái từ URL trình duyệt.
    public async Task<PaymentResultDto?> GetResultAsync(string txnRef)
    {
        var result = await db.Payments.AsNoTracking().Where(p => p.TxnRef == txnRef)
            .Select(p => new { p.Booking.Code, PaymentStatus = p.Status, p.Booking.Status })
            .FirstOrDefaultAsync();

        return result is null
            ? null
            : new PaymentResultDto(result.Code, result.PaymentStatus, result.Status.ToString());
    }

    public async Task<IReadOnlyList<PaymentDto>?> ListAsync(string userId, string bookingCode)
    {
        // Danh sách giao dịch cũng kiểm tra quyền sở hữu booking.
        var owned = await db.Bookings.AnyAsync(b =>
            b.Code == bookingCode && db.Guests.Any(g => g.GuestId == b.GuestId && g.UserId == userId));
        if (!owned) return null;

        return await db.Payments.AsNoTracking()
            .Where(p => p.Booking.Code == bookingCode)
            .OrderByDescending(p => p.CreatedAt)
            .Select(p => new PaymentDto(p.TxnRef, p.Method, p.Status, p.Amount, p.CreatedAt, p.PaidAt))
            .ToListAsync();
    }

    public async Task<BookingConfirmation?> GetConfirmationAsync(string txnRef)
{
    // Lấy email chủ booking và dữ liệu kỳ ở để gửi xác nhận sau khi thanh toán thành công.
    var x = await (
        from p in db.Payments
        join g in db.Guests on p.Booking.GuestId equals g.GuestId
        join u in db.Users on g.UserId equals u.Id
        where p.TxnRef == txnRef
        select new
        {
            u.Email, p.Booking.Code, p.Booking.CheckInDate,
            p.Booking.CheckOutDate, p.Booking.TotalAmount
        }).AsNoTracking().FirstOrDefaultAsync();

    if (x is null || string.IsNullOrWhiteSpace(x.Email)) return null;

    return new BookingConfirmation(x.Email, x.Code,
        $"{x.CheckInDate:dd/MM/yyyy}", $"{x.CheckOutDate:dd/MM/yyyy}", x.TotalAmount);
}
}
