using System.Data;
using ASPHotelM2631.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace ASPHotelM2631.Infrastructure.Persistence.RoomOperations;

public sealed class OnlineArrivalPreparationJob(AppDbContext db)
{
    private static readonly TimeSpan LocalOffset = TimeSpan.FromHours(7);

    public async Task<int> RunAsync(
        DateTimeOffset nowUtc,
        TimeOnly checkInTime,
        TimeSpan leadTime,
        CancellationToken cancellationToken = default)
    {
        var localNow = nowUtc.ToOffset(LocalOffset);
        var today = DateOnly.FromDateTime(localNow.DateTime);
        var vacantSince = today.AddDays(-3);

        // Phòng Available chưa có mốc dọn (dữ liệu cũ/mới seed) bắt đầu đếm từ hôm nay.
        await db.Rooms
            .Where(room => room.IsActive && room.Status == RoomStatus.Available
                && room.PreparationMarkedForDate == null)
            .ExecuteUpdateAsync(update => update.SetProperty(room => room.PreparationMarkedForDate, today),
                cancellationToken);

        // Sau 3 ngày trống kể từ lần dọn gần nhất, đưa phòng vào danh sách cần dọn.
        var vacantDue = await db.Rooms
            .Where(room => room.IsActive && room.Status == RoomStatus.Available
                && room.PreparationMarkedForDate <= vacantSince)
            .ExecuteUpdateAsync(update => update.SetProperty(room => room.Status, RoomStatus.Dirty),
                cancellationToken);

        // Chỉ bắt đầu từ giờ nhận phòng trừ leadTime (mặc định 2 giờ, theo UTC+7).
        if (localNow.TimeOfDay < checkInTime.ToTimeSpan() - leadTime)
            return vacantDue;

        // Chỉ booking Online đã Confirmed đến hôm nay; booking tại quầy do lễ tân chọn phòng.
        var roomTypeIds = await db.Bookings
            .Where(booking => booking.Source == "Online"
                && booking.Status == BookingStatus.Confirmed
                && booking.CheckInDate == today)
            .Select(booking => booking.RoomTypeId)
            .Distinct()
            .ToListAsync(cancellationToken);

        var prepared = 0;
        foreach (var roomTypeId in roomTypeIds)
        {
            await using var transaction = await db.Database.BeginTransactionAsync(
                IsolationLevel.ReadCommitted, cancellationToken);

            // Match the lock used when booking and checking in, so a room cannot
            // be assigned to two guests at the same time.
            await db.Database.SqlQuery<int>(
                    $"SELECT RoomTypeId AS Value FROM RoomTypes WITH (UPDLOCK, ROWLOCK) WHERE RoomTypeId = {roomTypeId}")
                .ToListAsync(cancellationToken);

            var arrivals = await db.Bookings
                .Where(booking => booking.Source == "Online"
                    && booking.Status == BookingStatus.Confirmed
                    && booking.CheckInDate == today
                    && booking.RoomTypeId == roomTypeId)
                .OrderBy(booking => booking.Id)
                .ToListAsync(cancellationToken);

            foreach (var booking in arrivals)
            {
                Room? room = null;
                if (booking.RoomId is { } assignedRoomId)
                    room = await db.Rooms.AsNoTracking().FirstOrDefaultAsync(
                        candidate => candidate.Id == assignedRoomId,
                        cancellationToken);

                if (booking.RoomId is not null && room is null)
                    continue;

                if (room is null)
                {
                    // Online booking chỉ giữ loại phòng lúc tạo; lúc gần check-in mới chọn RoomId.
                    var occupiedRoomIds = await db.Bookings
                        .Occupying(nowUtc.UtcDateTime)
                        .Where(other => other.Id != booking.Id
                            && other.RoomId != null
                            && other.CheckInDate < booking.CheckOutDate
                            && other.CheckOutDate > booking.CheckInDate)
                        .Select(other => other.RoomId!.Value)
                        .ToListAsync(cancellationToken);

                    var candidates = await db.Rooms.AsNoTracking()
                        .Where(candidate => candidate.IsActive
                            && candidate.RoomTypeId == booking.RoomTypeId
                            && candidate.RoomType.IsActive
                            && candidate.Status != RoomStatus.Maintenance
                            && candidate.Status != RoomStatus.Occupied
                            && !occupiedRoomIds.Contains(candidate.Id))
                        .ToListAsync(cancellationToken);

                    room = candidates
                        .OrderBy(candidate => candidate.PreparationMarkedForDate == today ? 0 : 1)
                        .ThenBy(candidate => candidate.Status == RoomStatus.Dirty ? 0 : 1)
                        .ThenBy(candidate => candidate.RoomNumber)
                        .FirstOrDefault();
                    if (room is null) continue;

                    booking.RoomId = room.Id;
                    await db.SaveChangesAsync(cancellationToken);
                }

                if (room.Status is RoomStatus.Maintenance or RoomStatus.Occupied)
                    continue;

                // Phòng đã được dọn/sẵn sàng hôm nay không bị đánh dấu Dirty lần nữa.
                var marked = await db.Rooms
                    .Where(candidate => candidate.Id == room.Id
                        && candidate.PreparationMarkedForDate != today
                        && candidate.Status == RoomStatus.Available)
                    .ExecuteUpdateAsync(update => update
                        .SetProperty(candidate => candidate.Status, RoomStatus.Dirty)
                        .SetProperty(candidate => candidate.PreparationMarkedForDate, today),
                        cancellationToken);
                if (marked == 0)
                    marked = await db.Rooms
                        .Where(candidate => candidate.Id == room.Id
                            && candidate.PreparationMarkedForDate != today
                            && candidate.Status != RoomStatus.Available
                            && candidate.Status != RoomStatus.Maintenance
                            && candidate.Status != RoomStatus.Occupied)
                        .ExecuteUpdateAsync(update => update
                            .SetProperty(candidate => candidate.PreparationMarkedForDate, today),
                            cancellationToken);
                prepared += marked;
            }

            await transaction.CommitAsync(cancellationToken);
        }

        return vacantDue + prepared;
    }
}
