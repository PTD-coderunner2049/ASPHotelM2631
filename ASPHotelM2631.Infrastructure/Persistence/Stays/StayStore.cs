using System.Data;
using ASPHotelM2631.Application.Common;
using ASPHotelM2631.Application.Rooms;
using ASPHotelM2631.Application.Stays;
using ASPHotelM2631.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace ASPHotelM2631.Infrastructure.Persistence.Stays;

public sealed class StayStore(AppDbContext db) : IStayStore
{
    // ---------- Tra cứu ----------
    public async Task<IReadOnlyList<StayDto>> SearchAsync(string? status, string? keyword)
    {
        var query = db.Bookings.AsNoTracking();
        if (!string.IsNullOrEmpty(status))
        {
            if (!Enum.TryParse<BookingStatus>(status, true, out var parsed)) return [];
            query = query.Where(booking => booking.Status == parsed);
        }
        if (!string.IsNullOrEmpty(keyword))
            query = query.Where(booking => booking.Code.Contains(keyword)
                || booking.Guest.FullName.Contains(keyword) || booking.Guest.Phone.Contains(keyword));

        return await ToDtosAsync(query.OrderBy(booking => booking.CheckInDate).ThenBy(booking => booking.Id).Take(100));
    }

    public async Task<OpResult<StayDto>> GetAsync(string code)
    {
        var list = await ToDtosAsync(db.Bookings.AsNoTracking().Where(booking => booking.Code == code));
        return list.Count == 0 ? NotFound() : OpResult<StayDto>.Ok(list[0]);
    }

    // ---------- F52: thông tin khách lưu trú ----------
    public Task<OpResult<StayDto>> UpdateGuestAsync(string code, GuestInfoRequest request) =>
        ModifyAsync(code, async booking =>
        {
            if (booking.Status is not (BookingStatus.Confirmed or BookingStatus.CheckedIn))
                return "Chỉ cập nhật khách cho đặt phòng đã xác nhận hoặc đang ở.";
            if (request.GuestCount > booking.RoomType.MaxGuests)
                return $"Loại phòng này tối đa {booking.RoomType.MaxGuests} khách.";

            var guest = await db.Guests.SingleAsync(guest => guest.GuestId == booking.GuestId);
            guest.IdNumber = request.IdNumber;
            if (!string.IsNullOrWhiteSpace(request.FullName)) guest.FullName = request.FullName.Trim();
            if (!string.IsNullOrWhiteSpace(request.Phone)) guest.Phone = request.Phone.Trim();
            booking.GuestCount = request.GuestCount;
            return null;
        });

    // ---------- F51: check-in ----------
    public Task<OpResult<StayDto>> CheckInAsync(string code, int? roomId, DateOnly today, DateTime now) =>
        ModifyAsync(code, async booking =>
        {
            // Check-in yêu cầu booking đã xác nhận, đúng ngày và có giấy tờ khách lưu trú.
            if (booking.Status != BookingStatus.Confirmed) return "Chỉ check-in đặt phòng ở trạng thái Confirmed.";
            if (today < booking.CheckInDate || today >= booking.CheckOutDate)
                return "Hôm nay không nằm trong thời gian lưu trú của đặt phòng.";
            if (!await db.Guests.AnyAsync(guest => guest.GuestId == booking.GuestId && guest.IdNumber != null && guest.IdNumber != ""))
                return "Chưa có CCCD/hộ chiếu. Hãy cập nhật thông tin khách trước.";

            // Ưu tiên phòng lễ tân chọn, sau đó phòng đã gán sẵn, cuối cùng tự chọn
            var wanted = roomId ?? booking.RoomId;
            var room = await FreeRooms(booking, today, booking.CheckOutDate)
                .Where(room => room.Status == RoomStatus.Available && (wanted == null || room.Id == wanted))
                .OrderBy(room => room.RoomNumber)
                .FirstOrDefaultAsync();
            if (room is null)
                return wanted is null
                    ? "Không còn phòng sạch và trống thuộc loại này."
                    : "Phòng không dùng được: khác loại, chưa dọn, đang bảo trì hoặc đã có khách.";

            // Gán phòng thực tế khi khách đến, rồi chuyển cả phòng và booking sang đang ở.
            room.Status = RoomStatus.Occupied;
            booking.RoomId = room.Id;
            booking.Status = BookingStatus.CheckedIn;
            booking.ActualCheckIn = now;
            return null;
        });

    // ---------- F53: check-out ----------
    public Task<OpResult<StayDto>> CheckOutAsync(string code, decimal collected, string method, DateTime now) =>
        ModifyAsync(code, async booking =>
        {
            if (booking.Status != BookingStatus.CheckedIn) return "Đặt phòng này chưa check-in hoặc đã check-out.";

            // Chốt tiền phòng, dịch vụ và số đã thanh toán trước khi ghi hóa đơn.
            var serviceAmount = await db.ServiceUsages
                .Where(usage => usage.BookingId == booking.Id && !usage.IsVoided)
                .SumAsync(usage => (decimal?)(usage.Quantity * usage.UnitPrice)) ?? 0;
            var invoice = await db.Invoices.FirstOrDefaultAsync(item => item.BookingId == booking.Id);
            var roomAmount = invoice?.RoomAmount ?? booking.TotalAmount;
            var total = roomAmount + serviceAmount;
            var balance = Math.Max(total - await PaidAsync(booking.Id), 0);
            if (collected != balance)
                return $"Số tiền cần thu là {balance:0} VND (collectedAmount phải đúng bằng số này).";

            if (balance > 0)
                db.Payments.Add(new Payment
                {
                    BookingId = booking.Id,
                    Type = "Payment",
                    Method = method,
                    Status = "Succeeded",
                    Amount = balance,
                    TxnRef = $"{booking.Code}C{Guid.NewGuid():N}",
                    CreatedAt = now,
                    PaidAt = now
                });

            // Hóa đơn và khoản thu còn thiếu được lưu cùng lần check-out.
            if (invoice is null)
            {
                invoice = new Invoice { BookingId = booking.Id, IssuedAt = now };
                db.Invoices.Add(invoice);
            }
            invoice.RoomAmount = roomAmount;
            invoice.ServiceAmount = serviceAmount;
            invoice.TotalAmount = total;
            invoice.Status = InvoiceStatus.Paid;

            // Sau khi khách rời đi, phòng cần dọn trước khi có thể đón khách tiếp.
            // Chỉ khi toàn bộ tiền còn phải thu đã được kiểm tra và hóa đơn được cập nhật
            // mới giải phóng phòng. Release chuyển phòng sang Dirty cho buồng phòng xử lý.
            if (booking.RoomId is { } roomId)
            {
                var room = await db.Rooms.SingleAsync(room => room.Id == roomId);
                Release(room);
            }
            booking.Status = BookingStatus.CheckedOut;
            booking.ActualCheckOut = now;
            return null;
        });

    // ---------- F57: gia hạn ----------
    public Task<OpResult<StayDto>> ExtendAsync(string code, DateOnly newCheckOut, DateOnly today) =>
        ModifyAsync(code, async booking =>
        {
            // Gia hạn kiểm tra các đêm mới và cập nhật tổng tiền theo giá từng đêm.
            if (booking.Status is not (BookingStatus.Confirmed or BookingStatus.CheckedIn))
                return "Chỉ gia hạn đặt phòng đã xác nhận hoặc đang ở.";
            if (newCheckOut <= booking.CheckOutDate || newCheckOut <= today)
                return "Ngày trả mới phải sau ngày trả hiện tại và sau hôm nay.";
            if (newCheckOut.DayNumber - booking.CheckInDate.DayNumber > StayRules.MaxNights)
                return $"Tổng thời gian lưu trú tối đa {StayRules.MaxNights} đêm.";

            // Chỉ kiểm tra các đêm tăng thêm
            if (await RoomAvailability.CountAsync(db, booking.RoomTypeId, booking.CheckOutDate, newCheckOut) <= 0)
                return "Loại phòng đã hết trong các đêm gia hạn.";
            if (booking.RoomId is { } roomId && !await FreeRooms(booking, booking.CheckOutDate, newCheckOut).AnyAsync(room => room.Id == roomId))
                return "Phòng hiện tại đã được gán cho khách khác (hoặc đang bảo trì). Hãy đổi phòng trước.";

            var rates = await db.SeasonalRates.AsNoTracking()
                .Where(rate => rate.RoomTypeId == booking.RoomTypeId
                    && rate.Start < newCheckOut
                    && rate.End >= booking.CheckOutDate)
                .OrderByDescending(rate => rate.Start)
                .ThenByDescending(rate => rate.Id)
                .ToListAsync();
            for (var night = booking.CheckOutDate; night < newCheckOut; night = night.AddDays(1))
                booking.TotalAmount += rates.FirstOrDefault(rate =>
                    rate.Start <= night && rate.End >= night)?.NightlyRate ?? booking.NightlyRate;
            booking.CheckOutDate = newCheckOut;
            return null;
        });

    // ---------- F57: đổi phòng (cùng loại) ----------
    public Task<OpResult<StayDto>> ChangeRoomAsync(string code, int roomId, DateOnly today) =>
        ModifyAsync(code, async booking =>
        {
            // Khách đang ở chỉ chuyển sang phòng Available; phòng cũ được đánh dấu cần dọn.
            if (booking.Status is not (BookingStatus.Confirmed or BookingStatus.CheckedIn))
                return "Chỉ đổi phòng cho đặt phòng đã xác nhận hoặc đang ở.";
            if (booking.RoomId == roomId) return "Khách đã ở phòng này.";

            var inHouse = booking.Status == BookingStatus.CheckedIn;
            var from = inHouse ? today : booking.CheckInDate;
            // Khách ở quá hạn vẫn phải kiểm tra ít nhất đêm nay
            var to = booking.CheckOutDate > from ? booking.CheckOutDate : from.AddDays(1);

            var target = await FreeRooms(booking, from, to).FirstOrDefaultAsync(room => room.Id == roomId);
            if (target is null || (inHouse && target.Status != RoomStatus.Available))
                return "Phòng mới không dùng được: khác loại, chưa dọn, đang bảo trì hoặc trùng lịch.";

            if (inHouse)
            {
                if (booking.RoomId is { } oldId)
                    Release(await db.Rooms.SingleAsync(room => room.Id == oldId));
                target.Status = RoomStatus.Occupied;
            }
            booking.RoomId = target.Id;
            return null;
        });

    // ---------- Dùng chung ----------

    // Trả phòng: cần dọn. Phòng đang bảo trì thì giữ nguyên.
    private static void Release(Room room)
    {
        // Check-out và đổi phòng dùng chung quy tắc: phòng vừa có khách rời đi phải dọn lại.
        // Maintenance được giữ nguyên vì sự cố cần xử lý trước khi phòng quay về quy trình dọn.
        if (room.Status != RoomStatus.Maintenance) room.Status = RoomStatus.Dirty;
    }

    // Phòng cùng loại, không bảo trì, không bị đặt phòng khác chiếm trong [from, to)
    private IQueryable<Room> FreeRooms(Booking booking, DateOnly from, DateOnly to)
    {
        var others = db.Bookings.Occupying(DateTime.UtcNow).Where(otherBooking => otherBooking.Id != booking.Id);
        return db.Rooms.Where(room => room.IsActive
            && room.RoomTypeId == booking.RoomTypeId
            && room.Status != RoomStatus.Maintenance
            && !others.Any(otherBooking => otherBooking.RoomId == room.Id && otherBooking.CheckInDate < to && otherBooking.CheckOutDate > from));
    }

    private async Task<decimal> PaidAsync(int bookingId) =>
        (await db.Payments.Where(payment => payment.BookingId == bookingId && payment.Status == "Succeeded")
            .Select(payment => new { payment.Type, payment.Amount }).ToListAsync())
        .Sum(payment => payment.Type == "Refund" ? -payment.Amount : payment.Amount);

    /// <param name="change">Trả về thông báo lỗi, hoặc null nếu thay đổi hợp lệ.</param>
    private async Task<OpResult<StayDto>> ModifyAsync(string code, Func<Booking, Task<string?>> change)
    {
        var typeId = await db.Bookings.Where(booking => booking.Code == code)
            .Select(booking => (int?)booking.RoomTypeId).FirstOrDefaultAsync();
        if (typeId is null) return NotFound();

        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);

            // Khóa loại phòng (giống BookingStore) để hai lễ tân không gán trùng một phòng
            await db.Database.SqlQuery<int>(
                    $"SELECT RoomTypeId AS Value FROM RoomTypes WITH (UPDLOCK, ROWLOCK) WHERE RoomTypeId = {typeId}")
                .ToListAsync();

            await db.Database.SqlQuery<int>(
                    $"SELECT BookingId AS Value FROM Bookings WITH (UPDLOCK, ROWLOCK) WHERE Code = {code}")
                .SingleAsync();

            var booking = await db.Bookings.Include(booking => booking.RoomType).SingleAsync(booking => booking.Code == code);
            var error = await change(booking);
            if (error is not null) return OpResult<StayDto>.Conflict(error);

            // Khóa booking và loại phòng giữ việc kiểm tra, đổi trạng thái và lưu trong một giao dịch.
            await db.SaveChangesAsync();
            await tx.CommitAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            return OpResult<StayDto>.Conflict("Đặt phòng vừa được người khác thay đổi, hãy thử lại.");
        }
        return await GetAsync(code);
    }

    private async Task<List<StayDto>> ToDtosAsync(IQueryable<Booking> query)
    {
        var stayRecords = await query.Select(booking => new
        {
            booking.Code, booking.Status, booking.Guest.FullName, booking.Guest.Phone, booking.Guest.IdNumber, booking.GuestCount,
            booking.RoomTypeId, TypeName = booking.RoomType.Name, booking.RoomId,
            RoomNumber = booking.Room != null ? booking.Room.RoomNumber : null,
            booking.CheckInDate, booking.CheckOutDate, booking.TotalAmount,
            InvoiceTotal = db.Invoices.Where(invoice => invoice.BookingId == booking.Id)
                .Select(invoice => (decimal?)invoice.TotalAmount).FirstOrDefault(),
            ServiceAmount = db.ServiceUsages.Where(usage => usage.BookingId == booking.Id && !usage.IsVoided)
                .Sum(usage => (decimal?)(usage.Quantity * usage.UnitPrice)) ?? 0,
            Payments = db.Payments.Where(payment => payment.BookingId == booking.Id && payment.Status == "Succeeded")
                .Select(payment => new { payment.Type, payment.Amount }).ToList(),
            booking.ActualCheckIn, booking.ActualCheckOut
        }).ToListAsync();

        return stayRecords.Select(stayData =>
        {
            var totalPaid = stayData.Payments.Sum(payment => payment.Type == "Refund" ? -payment.Amount : payment.Amount);
            var total = stayData.InvoiceTotal ?? stayData.TotalAmount + stayData.ServiceAmount;
            return new StayDto(
                stayData.Code, stayData.Status.ToString(), stayData.FullName, stayData.Phone, stayData.IdNumber, stayData.GuestCount,
                stayData.RoomTypeId, stayData.TypeName, stayData.RoomId, stayData.RoomNumber, stayData.CheckInDate, stayData.CheckOutDate,
                total, totalPaid, Math.Max(total - totalPaid, 0), stayData.ActualCheckIn, stayData.ActualCheckOut);
        }).ToList();
    }

    private static OpResult<StayDto> NotFound() => OpResult<StayDto>.NotFound("Không tìm thấy đặt phòng.");
}
