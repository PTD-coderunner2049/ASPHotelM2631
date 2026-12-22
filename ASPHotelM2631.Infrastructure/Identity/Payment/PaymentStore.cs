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
        // Chỉ chủ booking được tạo phiên thanh toán cho booking của mình.
        var b = await db.Bookings.AsNoTracking()
            .Where(x => x.Code == bookingCode && db.Guests.Any(g => g.GuestId == x.GuestId && g.UserId == userId))
            .Select(x => new { x.Id, x.Status, x.HoldExpiresAt, x.TotalAmount })
            .FirstOrDefaultAsync();
        if (b is null) return (StartCode.NotFound, null, "Không tìm thấy đặt phòng.");

        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);

        // Serialize payment-session creation per booking so concurrent requests
        // cannot both create a payable checkout session.
        await db.Database.SqlQuery<int>(
            $"SELECT BookingId AS Value FROM Bookings WITH (UPDLOCK, ROWLOCK) WHERE BookingId = {b.Id}")
            .SingleAsync();

        var currentBooking = await db.Bookings.AsNoTracking()
            .Where(x => x.Id == b.Id)
            .Select(x => new { x.Status, x.HoldExpiresAt, x.TotalAmount })
            .SingleAsync();

        if (currentBooking.Status != BookingStatus.Held
            || currentBooking.HoldExpiresAt is null
            || currentBooking.HoldExpiresAt <= nowUtc.AddMinutes(1))
            return (StartCode.NotPayable, null,
                "Đặt phòng không ở trạng thái chờ thanh toán hoặc sắp hết hạn giữ chỗ.");

        // Không tạo thêm phiên khi đã có giao dịch chờ hoặc đã nhận tiền.
        var hasExistingPayment = await db.Payments.AnyAsync(p =>
            p.BookingId == b.Id
            && (p.Status == "Pending" || p.Status == "Succeeded" || p.Status == "PaidNeedsRefund"));
        if (hasExistingPayment)
            return (StartCode.NotPayable, null,
                "Đã tồn tại giao dịch thanh toán cho đặt phòng này.");

        // TxnRef là khóa nối bản ghi nội bộ với ClientReferenceId của Stripe.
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

    public async Task FailPendingAsync(string txnRef) =>
        await db.Payments
            .Where(payment => payment.TxnRef == txnRef && payment.Status == "Pending")
            .ExecuteUpdateAsync(update => update.SetProperty(payment => payment.Status, "Failed"));

    public async Task<ApplyCode> ApplyAsync(GatewayResult r, DateTime now)
    {
        // Kết quả từ cổng thanh toán chỉ được ghi một lần và phải khớp số tiền.
        var pay = await db.Payments.AsNoTracking()
            .Where(p => p.TxnRef == r.TxnRef)
            .Select(p => new { p.PaymentId, p.BookingId, p.Amount, p.Status })
            .FirstOrDefaultAsync();
        if (pay is null) return ApplyCode.NotFound;
        if (pay.Amount != r.AmountVnd) return ApplyCode.InvalidAmount;
        if (pay.Status != "Pending") return ApplyCode.AlreadyProcessed;

        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);

        // UPDATE có điều kiện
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
                .Select(x => new { x.RoomTypeId, x.RoomId, x.Status, x.HoldExpiresAt,
                    x.CheckInDate, x.CheckOutDate })
                .FirstAsync();

            // Khóa loại phòng để không chen với lượt đặt khác
            await db.Database.SqlQuery<int>(
                $"SELECT RoomTypeId AS Value FROM RoomTypes WITH (UPDLOCK, ROWLOCK) WHERE RoomTypeId = {b.RoomTypeId}")
                .ToListAsync();

            // Khi hold đã hết hạn, phòng được chọn có thể đã được người khác giữ.
            // Kiểm tra cả công suất loại phòng và lịch của chính RoomId trước khi
            // xác nhận; tiền đã thu nhưng không còn phòng sẽ cần hoàn.
            var roomStillUsable = b.RoomId is not { } roomId || await db.Rooms
                .AnyAsync(room => room.Id == roomId && room.IsActive
                    && room.Status != RoomStatus.Maintenance);
            var roomStillFree = b.RoomId is not { } selectedRoomId || !await db.Bookings
                .Occupying(now).AnyAsync(other => other.Id != pay.BookingId
                    && other.RoomId == selectedRoomId && other.CheckInDate < b.CheckOutDate
                    && other.CheckOutDate > b.CheckInDate);
            var canConfirm = b.Status == BookingStatus.Held && roomStillUsable
                && (b.HoldExpiresAt > now
                    || (roomStillFree && await RoomAvailability.CountAsync(db,
                        b.RoomTypeId, b.CheckInDate, b.CheckOutDate) > 0));

            // Nếu không thể xác nhận, giữ tiền ở trạng thái cần hoàn để kế toán xử lý.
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
