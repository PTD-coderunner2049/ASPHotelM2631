using ASPHotelM2631.Application.Rooms;
using ASPHotelM2631.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace ASPHotelM2631.Infrastructure.Persistence;

public sealed class RoomTypeQueries(AppDbContext db) : IRoomTypeQueries
{
    public Task<RoomTypeRecord?> GetActiveAsync(int id) =>
        db.RoomTypes.AsNoTracking()
            .Where(t => t.Id == id && t.IsActive)      // loại phòng ngừng bán thì 404
            .Select(t => new RoomTypeRecord(
                t.Id, t.Name, t.Description, t.Amenities, t.ImageUrl, t.MaxGuests, t.BasePrice))
            .FirstOrDefaultAsync();

    public Task<int> CountAvailableAsync(int roomTypeId, DateOnly checkIn, DateOnly checkOut) =>
        RoomAvailability.CountAsync(db, roomTypeId, checkIn, checkOut);
}
