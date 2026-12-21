using System.Linq.Expressions;
using ASPHotelM2631.Application.Common;
using ASPHotelM2631.Application.Rooms;
using ASPHotelM2631.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace ASPHotelM2631.Infrastructure.Persistence.RoomOperations;

public sealed class RoomOperationStore(AppDbContext db) : IRoomOperationStore
{
    private static readonly Expression<Func<RoomIncident, IncidentDto>> ToDto = incident => new IncidentDto(
        incident.Id, incident.RoomId, incident.Room.RoomNumber, incident.Description, incident.BlocksRoom,
        incident.CreatedAt, incident.ResolvedAt, incident.Resolution);

    // ---------- F54: báº£ng tÃ¬nh tráº¡ng phÃ²ng ----------
    public async Task<IReadOnlyList<RoomBoardItem>> GetBoardAsync(DateOnly today)
    {
        var roomBoardData = await db.Rooms.AsNoTracking()
            .Where(room => room.IsActive)
            .OrderBy(room => room.Floor)
            .ThenBy(room => room.RoomNumber)
            .Select(room => new
            {
                room.Id,
                room.RoomNumber,
                room.Floor,
                RoomTypeName = room.RoomType.Name,
                room.MaxGuests,
                room.Status,
                CurrentStay = db.Bookings
                    .Where(booking => booking.RoomId == room.Id
                        && booking.Status == BookingStatus.CheckedIn)
                    .Select(booking => new { booking.Code, booking.CheckOutDate })
                    .FirstOrDefault(),
                HasArrivalToday = db.Bookings.Any(booking => booking.RoomId == room.Id
                    && booking.Status == BookingStatus.Confirmed
                    && booking.CheckInDate == today),
                UnresolvedIncidentCount = db.RoomIncidents.Count(incident =>
                    incident.RoomId == room.Id && incident.ResolvedAt == null)
            })
            .ToListAsync();

        return roomBoardData.Select(roomData => new RoomBoardItem(
            roomData.Id,
            roomData.RoomNumber,
            roomData.Floor,
            roomData.RoomTypeName, roomData.MaxGuests,
            roomData.Status.ToString(),
            roomData.CurrentStay?.Code,
            roomData.CurrentStay?.CheckOutDate,
            roomData.HasArrivalToday,
            roomData.UnresolvedIncidentCount)).ToList();
    }

    public async Task<RoomOperationDetailDto?> GetDetailAsync(int roomId)
    {
        var room = await db.Rooms.AsNoTracking()
            .Where(item => item.Id == roomId && item.IsActive)
            .FirstOrDefaultAsync();

        if (room is null) return null;

        var upcoming = await db.Bookings.AsNoTracking()
            .Where(booking => booking.RoomId == room.Id
                && booking.Status == BookingStatus.Confirmed
                && booking.CheckInDate >= StayRules.Today())
            .OrderBy(booking => booking.CheckInDate)
            .Select(booking => new RoomUpcomingBookingDto(booking.Code))
            .ToListAsync();

        return new RoomOperationDetailDto(room.Id, room.RoomNumber, room.Status.ToString(), upcoming);
    }
    // ---------- F55: buá»“ng phÃ²ng ----------
    public async Task<IReadOnlyList<RoomStatusDto>> GetCleaningListAsync()
    {
        var rooms = await db.Rooms.AsNoTracking()
            .Where(room => room.IsActive && (room.Status == RoomStatus.Dirty || room.Status == RoomStatus.Cleaning))
            .OrderBy(room => room.Floor).ThenBy(room => room.RoomNumber)
            .ToListAsync();
        return rooms.Select(Map).ToList();
    }

    public async Task<OpResult<RoomStatusDto>> SetCleaningStatusAsync(int roomId, RoomStatus target)
    {
        // Má»™t cÃ¢u UPDATE cÃ³ Ä‘iá»u kiá»‡n: khÃ´ng ghi Ä‘Ã¨ phÃ²ng Ä‘ang cÃ³ khÃ¡ch hoáº·c Ä‘ang báº£o trÃ¬
        var rooms = db.Rooms
            .Where(room => room.Id == roomId && room.IsActive
                && room.Status != RoomStatus.Occupied && room.Status != RoomStatus.Maintenance);
        var changed = target == RoomStatus.Available
            ? await rooms.ExecuteUpdateAsync(update => update
                .SetProperty(room => room.Status, target)
                // Đã dọn xong hôm nay: worker không đánh dấu Dirty lại cùng ngày.
                .SetProperty(room => room.PreparationMarkedForDate, StayRules.Today()))
            : await rooms.ExecuteUpdateAsync(update => update.SetProperty(room => room.Status, target));

        var room = await db.Rooms.AsNoTracking().FirstOrDefaultAsync(room => room.Id == roomId && room.IsActive);
        if (room is null) return OpResult<RoomStatusDto>.NotFound("KhÃ´ng tÃ¬m tháº¥y phÃ²ng.");
        return changed > 0
            ? OpResult<RoomStatusDto>.Ok(Map(room))
            : OpResult<RoomStatusDto>.Conflict("PhÃ²ng Ä‘ang cÃ³ khÃ¡ch hoáº·c Ä‘ang báº£o trÃ¬.");
    }

    // ---------- F56: sá»± cá»‘ phÃ²ng ----------
    public async Task<OpResult<IncidentDto>> ReportAsync(
        int roomId, string description, bool blocksRoom, string userId, DateTime now)
    {
        var room = await db.Rooms.FirstOrDefaultAsync(room => room.Id == roomId && room.IsActive);
        if (room is null) return OpResult<IncidentDto>.NotFound("KhÃ´ng tÃ¬m tháº¥y phÃ²ng.");

        var incident = new RoomIncident
        {
            RoomId = roomId,
            Description = description,
            BlocksRoom = blocksRoom,
            ReportedByUserId = userId,
            CreatedAt = now
        };
        db.RoomIncidents.Add(incident);
        // Sự cố chặn phòng mới chuyển sang Maintenance; báo cáo thường chỉ được ghi nhận.
        if (blocksRoom) room.Status = RoomStatus.Maintenance;
        await db.SaveChangesAsync();

        return OpResult<IncidentDto>.Ok(await FindAsync(incident.Id));
    }

    public async Task<IReadOnlyList<IncidentDto>> ListIncidentsAsync(bool openOnly) =>
        await db.RoomIncidents.AsNoTracking()
            .Where(incident => !openOnly || incident.ResolvedAt == null)
            .OrderByDescending(incident => incident.CreatedAt)
            .Take(100)
            .Select(ToDto)
            .ToListAsync();

    public async Task<OpResult<IncidentDto>> UpdateAsync(
        int incidentId, string description, bool blocksRoom, DateTime now)
    {
        var incident = await db.RoomIncidents
            .Include(item => item.Room)
            .FirstOrDefaultAsync(item => item.Id == incidentId);
        if (incident is null)
            return OpResult<IncidentDto>.NotFound("Không tìm thấy sự cố.");
        if (incident.ResolvedAt is not null)
            return OpResult<IncidentDto>.Conflict("Sự cố đã hoàn tất và không thể cập nhật.");

        var wasBlocking = incident.BlocksRoom;
        incident.Description = description;
        incident.BlocksRoom = blocksRoom;
        if (blocksRoom) incident.Room.Status = RoomStatus.Maintenance;

        await db.SaveChangesAsync();

        if (wasBlocking && !blocksRoom)
        {
            var hasOtherBlockingIncident = await db.RoomIncidents.AnyAsync(other =>
                other.RoomId == incident.RoomId
                && other.Id != incident.Id
                && other.BlocksRoom
                && other.ResolvedAt == null);
            if (!hasOtherBlockingIncident && incident.Room.Status == RoomStatus.Maintenance)
            {
                var occupied = await db.Bookings.AnyAsync(booking =>
                    booking.RoomId == incident.RoomId
                    && booking.Status == BookingStatus.CheckedIn);
                incident.Room.Status = occupied ? RoomStatus.Occupied : RoomStatus.Dirty;
                await db.SaveChangesAsync();
            }
        }

        return OpResult<IncidentDto>.Ok(await FindAsync(incidentId));
    }

   
    public async Task<OpResult<IncidentDto>> ResolveAsync(
        int incidentId, string resolution, DateTime now)
    {
        var incident = await db.RoomIncidents
            .FirstOrDefaultAsync(incident => incident.Id == incidentId);

        if (incident is null)
            return OpResult<IncidentDto>.NotFound("KhÃ´ng tÃ¬m tháº¥y sá»± cá»‘.");

        if (incident.ResolvedAt is not null)
            return OpResult<IncidentDto>.Conflict("Sá»± cá»‘ Ä‘Ã£ Ä‘Æ°á»£c xá»­ lÃ½.");

        incident.ResolvedAt = now;
        incident.Resolution = resolution;

        // Chá»‰ kiá»ƒm tra sá»± cá»‘ thuá»™c cÃ¹ng má»™t phÃ²ng
        await db.SaveChangesAsync();

        if (incident.BlocksRoom)
        {
            // Nếu không còn sự cố chặn phòng nào khác, trả phòng về Occupied hoặc Dirty.
            var occupied = await db.Bookings.AnyAsync(booking =>
                booking.RoomId == incident.RoomId
                && booking.Status == BookingStatus.CheckedIn);
            await db.Rooms
                .Where(room => room.Id == incident.RoomId
                    && room.Status == RoomStatus.Maintenance
                    && !db.RoomIncidents.Any(other =>
                        other.RoomId == room.Id
                        && other.BlocksRoom
                        && other.ResolvedAt == null))
                .ExecuteUpdateAsync(update => update.SetProperty(
                    room => room.Status,
                    occupied ? RoomStatus.Occupied : RoomStatus.Dirty));
        }

        return OpResult<IncidentDto>.Ok(await FindAsync(incidentId));
    }


    private Task<IncidentDto> FindAsync(int id) =>
        db.RoomIncidents.AsNoTracking().Where(incident => incident.Id == id).Select(ToDto).SingleAsync();

    private static RoomStatusDto Map(Room room) => new(room.Id, room.RoomNumber, room.Status.ToString());
}
