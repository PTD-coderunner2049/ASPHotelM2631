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

    // ---------- F54: bảng tình trạng phòng ----------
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
            roomData.RoomTypeName,
            roomData.Status.ToString(),
            roomData.CurrentStay?.Code,
            roomData.CurrentStay?.CheckOutDate,
            roomData.HasArrivalToday,
            roomData.UnresolvedIncidentCount)).ToList();
    }
    // ---------- F55: buồng phòng ----------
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
        // Một câu UPDATE có điều kiện: không ghi đè phòng đang có khách hoặc đang bảo trì
        var changed = await db.Rooms
            .Where(room => room.Id == roomId && room.IsActive
                && room.Status != RoomStatus.Occupied && room.Status != RoomStatus.Maintenance)
            .ExecuteUpdateAsync(update => update.SetProperty(room => room.Status, target));

        var room = await db.Rooms.AsNoTracking().FirstOrDefaultAsync(room => room.Id == roomId && room.IsActive);
        if (room is null) return OpResult<RoomStatusDto>.NotFound("Không tìm thấy phòng.");
        return changed > 0
            ? OpResult<RoomStatusDto>.Ok(Map(room))
            : OpResult<RoomStatusDto>.Conflict("Phòng đang có khách hoặc đang bảo trì.");
    }

    // ---------- F56: sự cố phòng ----------
    public async Task<OpResult<IncidentDto>> ReportAsync(
        int roomId, string description, bool blocksRoom, string userId, DateTime now)
    {
        var room = await db.Rooms.FirstOrDefaultAsync(room => room.Id == roomId && room.IsActive);
        if (room is null) return OpResult<IncidentDto>.NotFound("Không tìm thấy phòng.");

        var incident = new RoomIncident
        {
            RoomId = roomId,
            Description = description,
            BlocksRoom = blocksRoom,
            ReportedByUserId = userId,
            CreatedAt = now
        };
        db.RoomIncidents.Add(incident);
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

    public async Task<OpResult<IncidentDto>> ResolveAsync(int incidentId, string resolution, DateTime now)
    {
        var incident = await db.RoomIncidents.Include(incident => incident.Room).FirstOrDefaultAsync(incident => incident.Id == incidentId);
        if (incident is null) return OpResult<IncidentDto>.NotFound("Không tìm thấy sự cố.");
        if (incident.ResolvedAt is not null) return OpResult<IncidentDto>.Conflict("Sự cố đã được xử lý.");

        incident.ResolvedAt = now;
        incident.Resolution = resolution;

        // Mở lại phòng khi không còn sự cố chặn nào khác
        if (incident.BlocksRoom && incident.Room.Status == RoomStatus.Maintenance
            && !await db.RoomIncidents.AnyAsync(incident => incident.RoomId == incident.RoomId
                && incident.Id != incidentId && incident.BlocksRoom && incident.ResolvedAt == null))
        {
            var occupied = await db.Bookings.AnyAsync(booking =>
                booking.RoomId == incident.RoomId && booking.Status == BookingStatus.CheckedIn);
            incident.Room.Status = occupied ? RoomStatus.Occupied : RoomStatus.Dirty;
        }
        await db.SaveChangesAsync();

        return OpResult<IncidentDto>.Ok(await FindAsync(incidentId));
    }

    private Task<IncidentDto> FindAsync(int id) =>
        db.RoomIncidents.AsNoTracking().Where(incident => incident.Id == id).Select(ToDto).SingleAsync();

    private static RoomStatusDto Map(Room room) => new(room.Id, room.RoomNumber, room.Status.ToString());
}