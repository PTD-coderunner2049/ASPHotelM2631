using ASPHotelM2631.Application.Admin.RoomTypes;
using ASPHotelM2631.Application.Common;
using ASPHotelM2631.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace ASPHotelM2631.Infrastructure.Persistence.Admin.RoomTypes;

public sealed class RoomTypeAdminStore(AppDbContext db) : IRoomTypeAdminStore
{
    public async Task<IReadOnlyList<RoomTypeDto>> ListAsync(bool? active) => (await db.RoomTypes.AsNoTracking().Where(x => active == null || x.IsActive == active).OrderBy(x => x.Name).ToListAsync()).Select(Map).ToList();
    public async Task<RoomTypeDto?> GetAsync(int id) { var x = await db.RoomTypes.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id); return x is null ? null : Map(x); }
    public Task<bool> NameExistsAsync(string name, int? excludingId = null) => db.RoomTypes.AnyAsync(x => x.Name.ToLower() == name.ToLower() && (!excludingId.HasValue || x.Id != excludingId));
    public async Task<OpResult<RoomTypeDto>> SaveAsync(int? id, RoomTypeRequest r)
    {
        var x = id.HasValue ? await db.RoomTypes.FindAsync(id) : new RoomType();
        if (x is null) return OpResult<RoomTypeDto>.NotFound("Không tìm thấy loại phòng.");
        x.Name = r.Name!.Trim(); x.Description = r.Description?.Trim(); x.Amenities = string.Join(',', r.Amenities ?? []); x.ImageUrl = r.ImageUrl?.Trim(); x.MaxGuests = r.MaxGuests; x.BasePrice = r.BasePrice;
        if (!id.HasValue) db.RoomTypes.Add(x);
        await db.SaveChangesAsync();
        return OpResult<RoomTypeDto>.Ok((await GetAsync(x.Id))!);
    }
    public async Task<OpResult<RoomTypeDto>> SetStatusAsync(int id, bool active)
    {
        var x = await db.RoomTypes.FindAsync(id); if (x is null) return OpResult<RoomTypeDto>.NotFound("Không tìm thấy loại phòng.");
        x.IsActive = active; await db.SaveChangesAsync(); return OpResult<RoomTypeDto>.Ok((await GetAsync(id))!);
    }
    public async Task<OpResult<bool>> DeleteAsync(int id)
    {
        var x = await db.RoomTypes.FindAsync(id); if (x is null) return OpResult<bool>.NotFound("Không tìm thấy loại phòng.");
        if (await db.Rooms.AnyAsync(r => r.RoomTypeId == id) || await db.Bookings.AnyAsync(b => b.RoomTypeId == id)) return OpResult<bool>.Conflict("Loại phòng đã có dữ liệu, hãy vô hiệu hóa thay vì xóa.");
        db.RoomTypes.Remove(x); await db.SaveChangesAsync(); return OpResult<bool>.Ok(true);
    }
    private static RoomTypeDto Map(RoomType x) => new(x.Id, x.Name, x.Description, x.Amenities.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries), x.ImageUrl, x.MaxGuests, x.BasePrice, x.IsActive);
}
