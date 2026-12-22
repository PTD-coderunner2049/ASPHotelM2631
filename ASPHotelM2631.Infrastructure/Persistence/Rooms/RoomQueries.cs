using System.Linq.Expressions;
using ASPHotelM2631.Application.Rooms;
using ASPHotelM2631.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace ASPHotelM2631.Infrastructure.Persistence.Rooms;

public sealed class RoomQueries(AppDbContext db) : IRoomQueries
{
    private static readonly Expression<Func<Room, RoomDto>> ToDto = r => new RoomDto(
        r.Id, r.RoomNumber, r.Floor, r.MaxGuests,
        new RoomTypeDto(r.RoomType.Id, r.RoomType.Name, r.RoomType.Description,
                        r.RoomType.Amenities, r.RoomType.ImageUrl,
                        r.RoomType.BasePrice, r.RoomType.IsActive),
        null);

    private IQueryable<Room> PublicRooms() =>
        db.Rooms.AsNoTracking()
            .Where(r => r.IsActive && r.RoomType.IsActive && r.Status != RoomStatus.Maintenance);

    public async Task<PagedResult<RoomDto>> SearchAsync(RoomSearchRequest c)
    {
        // Tìm phòng vật lý để khách chọn. Booking cũ chưa gán RoomId vẫn chiếm
        // công suất loại phòng, nên phải tính cả hai mức trước khi hiển thị.
        var rooms = PublicRooms();

        if (c.RoomTypeId is { } typeId) rooms = rooms.Where(r => r.RoomTypeId == typeId);
        if (c.Guests is { } guests) rooms = rooms.Where(r => r.MaxGuests >= guests);
        if (c.MinPrice is { } min) rooms = rooms.Where(r => r.RoomType.BasePrice >= min);
        if (c.MaxPrice is { } max) rooms = rooms.Where(r => r.RoomType.BasePrice <= max);

        // Khoảng ngày là [checkIn, checkOut). Loại phòng đã hết công suất thì
        // không trả thẻ phòng nào, kể cả khi booking cũ chưa gán RoomId.
        if (c.CheckIn is { } checkIn && c.CheckOut is { } checkOut)
        {
            var occupying = db.Bookings.Occupying(DateTime.UtcNow);
            rooms = rooms.Where(r => !occupying.Any(b => b.RoomId == r.Id
                && b.CheckInDate < checkOut && b.CheckOutDate > checkIn));

            var candidates = await rooms.OrderBy(r => r.RoomType.BasePrice)
                .ThenBy(r => r.RoomNumber).Select(ToDto).ToListAsync();
            var slotsByType = new Dictionary<int, int>();
            var available = new List<RoomDto>();
            foreach (var candidate in candidates)
            {
                var candidateTypeId = candidate.RoomType.Id;
                if (!slotsByType.TryGetValue(candidateTypeId, out var slots))
                {
                    slots = await RoomAvailability.CountAsync(db, candidateTypeId, checkIn, checkOut);
                    slotsByType[candidateTypeId] = slots;
                }
                if (slots <= 0) continue;
                available.Add(candidate);
                slotsByType[candidateTypeId] = slots - 1;
            }
            return new PagedResult<RoomDto>(available.Skip((c.Page - 1) * c.PageSize)
                .Take(c.PageSize).ToList(), c.Page, c.PageSize, available.Count);
        }

        var total = await rooms.CountAsync();

        var items = await rooms
            .OrderBy(r => r.RoomType.BasePrice).ThenBy(r => r.RoomNumber)
            .Skip((c.Page - 1) * c.PageSize).Take(c.PageSize)
            .Select(ToDto)
            .ToListAsync();

        return new PagedResult<RoomDto>(items, c.Page, c.PageSize, total);
    }

    // id là Room.Id trong DB, không phải RoomNumber hiển thị ở FE.
    public Task<RoomDto?> GetAsync(int id) =>
        PublicRooms().Where(r => r.Id == id).Select(ToDto).FirstOrDefaultAsync();

    public async Task<IReadOnlyList<RoomTypeDto>> GetRoomTypesAsync() =>
        await db.RoomTypes.AsNoTracking()
            .Where(t => t.IsActive)
            .OrderBy(t => t.BasePrice)
            .Select(t => new RoomTypeDto(
                t.Id, t.Name, t.Description, t.Amenities, t.ImageUrl,
                t.BasePrice, t.IsActive))
            .ToListAsync();
}
