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
        // F551: mốc ngày/giờ buồng phòng dùng UTC+7, không phụ thuộc múi giờ máy chủ.
        // Kết quả RunAsync là số phòng được đánh dấu trong lần quét này.
        var localNow = nowUtc.ToOffset(LocalOffset);
        var today = DateOnly.FromDateTime(localNow.DateTime);
        // Phòng Available có mốc chuẩn bị từ ngày này trở về trước đã trống ít nhất 3 ngày lịch.
        var vacantSince = today.AddDays(-3);

        // Dữ liệu cũ có thể chưa có PreparationMarkedForDate. Gán mốc hôm nay một lần
        // để không coi các phòng đó đã trống quá 3 ngày ngay khi worker chạy lần đầu.
        // Phòng Available chưa có mốc dọn (dữ liệu cũ/mới seed) bắt đầu đếm từ hôm nay.
        await db.Rooms
            .Where(room => room.IsActive && room.Status == RoomStatus.Available
                && room.PreparationMarkedForDate == null)
            .ExecuteUpdateAsync(update => update.SetProperty(room => room.PreparationMarkedForDate, today),
                cancellationToken);

        // Available đủ 3 ngày từ PreparationMarkedForDate sẽ thành Dirty.
        // API housekeeping chỉ đọc Dirty/Cleaning nên phòng này xuất hiện ở "Cần dọn".
        // Chỉ phòng đang hoạt động và thực sự Available mới bị chuyển sang Dirty.
        // ExecuteUpdateAsync cập nhật trực tiếp trong DB, nên lần quét kế tiếp không đánh dấu lại.
        var vacantDue = await db.Rooms
            .Where(room => room.IsActive && room.Status == RoomStatus.Available
                && room.PreparationMarkedForDate <= vacantSince)
            .ExecuteUpdateAsync(update => update.SetProperty(room => room.Status, RoomStatus.Dirty),
                cancellationToken);

        // Nếu giờ địa phương hiện tại + leadTime đã chạm CheckInTime của booking,
        // lượt đó mới được gán phòng và đưa phòng vào nhóm cần dọn.
        // Ví dụ nhận 17:00, lead 2 giờ => từ 15:00 mới chuẩn bị phòng.
        // checkInTime là giá trị dự phòng cho bản ghi cũ chưa có giờ hợp lệ.
        var readyUntil = localNow.TimeOfDay + leadTime;
        var latestDueTime = readyUntil >= TimeSpan.FromDays(1)
            ? TimeOnly.MaxValue : TimeOnly.FromTimeSpan(readyUntil);

        // Chỉ booking Online/Confirmed đến hôm nay được tự chọn phòng vật lý.
        // Booking tại quầy do lễ tân chọn phòng sạch khi check-in, không vào nhánh này.
        var roomTypeIds = await db.Bookings
            .Where(booking => booking.Source == "Online"
                && booking.Status == BookingStatus.Confirmed
                && booking.CheckInDate == today
                && (booking.CheckInTime == default
                    ? checkInTime <= latestDueTime
                    : booking.CheckInTime <= latestDueTime))
            .Select(booking => booking.RoomTypeId)
            .Distinct()
            .ToListAsync(cancellationToken);

        var prepared = 0;
        foreach (var roomTypeId in roomTypeIds)
        {
            await using var transaction = await db.Database.BeginTransactionAsync(
                IsolationLevel.ReadCommitted, cancellationToken);

            // UPDLOCK cùng thứ tự với BookingStore/StayStore trước khi gán RoomId;
            // hai request/worker không thể cùng chọn một phòng vật lý.
            await db.Database.SqlQuery<int>(
                    $"SELECT RoomTypeId AS Value FROM RoomTypes WITH (UPDLOCK, ROWLOCK) WHERE RoomTypeId = {roomTypeId}")
                .ToListAsync(cancellationToken);

            var arrivals = await db.Bookings
                .Where(booking => booking.Source == "Online"
                    && booking.Status == BookingStatus.Confirmed
                    && booking.CheckInDate == today
                    && (booking.CheckInTime == default
                        ? checkInTime <= latestDueTime
                        : booking.CheckInTime <= latestDueTime)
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

                    // Loại các phòng đang có khách, bảo trì hoặc đã bị booking khác chiếm cùng kỳ.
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

                    // Booking online chỉ có RoomTypeId lúc đặt; tới gần check-in mới lưu RoomId.
                    booking.RoomId = room.Id;
                    await db.SaveChangesAsync(cancellationToken);
                }

                if (room.Status is RoomStatus.Maintenance or RoomStatus.Occupied)
                    continue;

                // Phòng đã được dọn/sẵn sàng hôm nay không bị đánh dấu Dirty lần nữa.
                // Phòng Available chưa được chuẩn bị hôm nay chuyển thành Dirty để hiện ở "Cần dọn".
                // PreparationMarkedForDate cũng ngăn worker đưa cùng phòng vào danh sách lặp lại trong ngày.
                var marked = await db.Rooms
                    .Where(candidate => candidate.Id == room.Id
                        && candidate.PreparationMarkedForDate != today
                        && candidate.Status == RoomStatus.Available)
                    .ExecuteUpdateAsync(update => update
                        .SetProperty(candidate => candidate.Status, RoomStatus.Dirty)
                        .SetProperty(candidate => candidate.PreparationMarkedForDate, today),
                        cancellationToken);
                // Phòng đã Dirty/Cleaning chỉ cần ghi nhận đã xét hôm nay, không đổi trạng thái.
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
