using ASPHotelM2631.Application.Admin.Rooms;
using ASPHotelM2631.Application.Common;
using ASPHotelM2631.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace ASPHotelM2631.Infrastructure.Persistence.Admin.Rooms;

public sealed class RoomAdminStore(AppDbContext db) : IRoomAdminStore
{
    public async Task<IReadOnlyList<RoomDto>> ListAsync(int? floor, int? typeId, string? status, bool? active) =>
        await db.Rooms.AsNoTracking()
            .Where(x => (!floor.HasValue || x.Floor == floor)
                && (!typeId.HasValue || x.RoomTypeId == typeId)
                && (!active.HasValue || x.IsActive == active)
                && (string.IsNullOrWhiteSpace(status) || x.Status.ToString() == status))
            .OrderBy(x => x.Floor).ThenBy(x => x.RoomNumber)
            .Select(ToDto).ToListAsync();

    public Task<RoomDto?> GetAsync(int id) =>
        db.Rooms.AsNoTracking().Where(x => x.Id == id).Select(ToDto).SingleOrDefaultAsync();

    public Task<bool> NumberExistsAsync(string number, int? excludingId = null) =>
        db.Rooms.AnyAsync(x => x.RoomNumber.ToLower() == number.ToLower()
            && (!excludingId.HasValue || x.Id != excludingId));

    public Task<bool> ActiveRoomTypeAsync(int id) =>
        db.RoomTypes.AnyAsync(x => x.Id == id && x.IsActive);

    public async Task<OpResult<RoomDto>> SaveAsync(int? id, RoomRequest request)
    {
        var room = id.HasValue ? await db.Rooms.FindAsync(id) : new Room();
        if (room is null) return OpResult<RoomDto>.NotFound("Không tìm thấy phòng.");
        if (request.MaxGuests < 1) return OpResult<RoomDto>.Invalid("Sức chứa phải từ 1 khách.");

        if (id.HasValue && room.RoomTypeId != request.RoomTypeId
            && (room.Status == RoomStatus.Occupied
                || await db.Bookings.AnyAsync(b => b.RoomId == id
                    && b.CheckOutDate >= DateOnly.FromDateTime(DateTime.UtcNow)
                    && b.Status != BookingStatus.Cancelled)))
            return OpResult<RoomDto>.Conflict("Không thể đổi loại phòng vì phòng đang được sử dụng.");

        room.RoomNumber = request.RoomNumber!.Trim();
        room.Floor = request.Floor;
        room.RoomTypeId = request.RoomTypeId;
        room.MaxGuests = request.MaxGuests;
        if (request.Status is not null && Enum.TryParse<RoomStatus>(request.Status, out var status))
            room.Status = status;
        if (!id.HasValue) db.Rooms.Add(room);
        await db.SaveChangesAsync();
        return OpResult<RoomDto>.Ok((await GetAsync(room.Id))!);
    }

    public async Task<OpResult<RoomDto>> SetStatusAsync(int id, string status)
    {
        var room = await db.Rooms.FindAsync(id);
        if (room is null) return OpResult<RoomDto>.NotFound("Không tìm thấy phòng.");
        if (room.Status == RoomStatus.Occupied)
            return OpResult<RoomDto>.Conflict("Không thể đổi trạng thái phòng đang có khách.");
        room.Status = Enum.Parse<RoomStatus>(status);
        await db.SaveChangesAsync();
        return OpResult<RoomDto>.Ok((await GetAsync(id))!);
    }

    public async Task<OpResult<RoomDto>> SetActiveAsync(int id, bool active)
    {
        var room = await db.Rooms.FindAsync(id);
        if (room is null) return OpResult<RoomDto>.NotFound("Không tìm thấy phòng.");
        if (!active && room.Status == RoomStatus.Occupied)
            return OpResult<RoomDto>.Conflict("Không thể vô hiệu hóa phòng đang có khách.");
        room.IsActive = active;
        await db.SaveChangesAsync();
        return OpResult<RoomDto>.Ok((await GetAsync(id))!);
    }

    public async Task<OpResult<bool>> DeleteAsync(int id)
    {
        var room = await db.Rooms.FindAsync(id);
        if (room is null) return OpResult<bool>.NotFound("Không tìm thấy phòng.");
        if (await db.Bookings.AnyAsync(b => b.RoomId == id)
            || await db.RoomIncidents.AnyAsync(i => i.RoomId == id))
            return OpResult<bool>.Conflict("Phòng đã có dữ liệu, hãy vô hiệu hóa thay vì xóa.");
        db.Rooms.Remove(room);
        await db.SaveChangesAsync();
        return OpResult<bool>.Ok(true);
    }

    private static readonly System.Linq.Expressions.Expression<Func<Room, RoomDto>> ToDto =
        x => new RoomDto(x.Id, x.RoomNumber, x.Floor, x.RoomTypeId, x.RoomType.Name,
            x.MaxGuests, x.Status.ToString(), x.IsActive);
}
