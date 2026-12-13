using ASPHotelM2631.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace ASPHotelM2631.Infrastructure.Persistence;

internal static class RoomAvailability
{
    // Booking còn chiếm chỗ: đã xác nhận, đang ở, hoặc đang giữ chỗ mà chưa hết hạn
    public static IQueryable<Booking> Occupying(this IQueryable<Booking> bookings, DateTime nowUtc) =>
        bookings.Where(b => b.Status == BookingStatus.Confirmed
                         || b.Status == BookingStatus.CheckedIn
                         || (b.Status == BookingStatus.Held && b.HoldExpiresAt > nowUtc)
                         || (b.Status == BookingStatus.Pending && (b.HoldExpiresAt > nowUtc
                             || b.Source == Booking.WalkInSource || b.Source == Booking.PhoneSource)));

    public static async Task<int> CountAsync(AppDbContext db, int roomTypeId, DateOnly checkIn, DateOnly checkOut,
        int? excludedBookingId = null, CancellationToken cancellationToken = default)
    {
        // Booking online giữ công suất theo loại phòng; chưa cần có RoomId cụ thể.
        // Công suất chỉ tính phòng đang hoạt động và không bảo trì.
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

        // Tính từng đêm của [checkIn, checkOut), rồi lấy số phòng còn ít nhất.
        // Nhờ vậy booking chồng lấn một phần kỳ ở vẫn được tính đúng.
        var minLeft = capacity;
        for (var night = checkIn; night < checkOut; night = night.AddDays(1))
        {
            var booked = bookings.Count(b => b.CheckInDate <= night && b.CheckOutDate > night);
            minLeft = Math.Min(minLeft, capacity - booked);
        }
        return Math.Max(minLeft, 0);
    }
}
