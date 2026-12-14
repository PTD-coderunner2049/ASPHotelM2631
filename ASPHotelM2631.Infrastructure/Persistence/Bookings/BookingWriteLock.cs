using Microsoft.EntityFrameworkCore;

namespace ASPHotelM2631.Infrastructure.Persistence.Bookings;

public static class BookingWriteLock
{
    public static async Task LockBookingForUpdateAsync(this AppDbContext db, int bookingId,
        CancellationToken cancellationToken = default)
    {
        if (!db.Database.IsSqlServer())
            return;

        // Call within the write transaction so room service, invoice and check-out use the same lock.
        await db.Database.SqlQuery<int>(
                $"SELECT BookingId AS Value FROM Bookings WITH (UPDLOCK, ROWLOCK) WHERE BookingId = {bookingId}")
            .SingleAsync(cancellationToken);
    }
}
