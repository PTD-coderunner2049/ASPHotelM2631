using ASPHotelM2631.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace ASPHotelM2631.Infrastructure.Persistence;

internal static class RoomAvailability
{
    // Một booking chiếm công suất khi Confirmed/CheckedIn; Held chỉ tính khi chưa hết hạn.
    // Pending tại quầy/điện thoại vẫn được tính; Pending online chỉ tính khi hold còn hạn.
    // Điều kiện này dùng chung cho tìm công suất, tạo hold và kiểm tra gia hạn.
    public static IQueryable<Booking> Occupying(this IQueryable<Booking> bookings, DateTime nowUtc) =>
        bookings.Where(b => b.Status == BookingStatus.Confirmed
                         || b.Status == BookingStatus.CheckedIn
                         || (b.Status == BookingStatus.Held && b.HoldExpiresAt > nowUtc)
                         || (b.Status == BookingStatus.Pending && (b.HoldExpiresAt > nowUtc
                             || b.Source == Booking.WalkInSource || b.Source == Booking.PhoneSource)));

    public static async Task<int> CountAsync(AppDbContext db, int roomTypeId, DateOnly checkIn, DateOnly checkOut,
        int? excludedBookingId = null, CancellationToken cancellationToken = default)
    {
        // F423/F431: online booking giữ công suất theo RoomTypeId, chưa có RoomId.
        // Đếm phòng vật lý còn hoạt động, cùng loại và không Maintenance làm sức chứa.
        var capacity = await db.Rooms.CountAsync(r =>
            r.IsActive && r.RoomTypeId == roomTypeId && r.Status != RoomStatus.Maintenance, cancellationToken);
        if (capacity == 0) return 0;

        var bookings = await db.Bookings.AsNoTracking()
            .Occupying(DateTime.UtcNow)
            .Where(b => b.RoomTypeId == roomTypeId
                     && (excludedBookingId == null || b.Id != excludedBookingId)
                     && b.CheckInDate < checkOut && b.CheckOutDate > checkIn)
            .Select(b => new { b.CheckInDate, b.CheckOutDate })
            .ToListAsync(cancellationToken);

        // Lấy các booking chiếm loại phòng và giao với khoảng [checkIn, checkOut).
        // Mỗi đêm trừ số booking đang chiếm; kết quả là số phòng còn ít nhất
        // trong toàn kỳ, nên chỉ cần một đêm hết phòng thì không cho tạo hold.
        var minLeft = capacity;
        for (var night = checkIn; night < checkOut; night = night.AddDays(1))
        {
            var booked = bookings.Count(b => b.CheckInDate <= night && b.CheckOutDate > night);
            minLeft = Math.Min(minLeft, capacity - booked);
        }
        return Math.Max(minLeft, 0);
    }
}
