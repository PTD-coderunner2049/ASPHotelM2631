using ASPHotelM2631.Application.Rooms;
using ASPHotelM2631.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace ASPHotelM2631.Infrastructure.Persistence;

public sealed class RoomTypeQueries(AppDbContext db) : IRoomTypeQueries
{
    // API công khai chỉ trả loại phòng còn hoạt động; loại ngừng bán được xem như không tồn tại.
    public Task<RoomTypeRecord?> GetActiveAsync(int id) =>
        db.RoomTypes.AsNoTracking()
            .Where(t => t.Id == id && t.IsActive)      // loại phòng ngừng bán thì 404
            .Select(t => new RoomTypeRecord(
                t.Id, t.Name, t.Description, t.Amenities, t.ImageUrl, t.BasePrice,
                db.Rooms.Where(room => room.RoomTypeId == t.Id && room.IsActive
                    && room.Status != RoomStatus.Maintenance)
                    .Select(room => (int?)room.MaxGuests).Max() ?? 0))
            .FirstOrDefaultAsync();

    // Dùng cùng phép tính công suất với bước giữ chỗ để thông tin chi tiết nhất quán.
    public Task<int> CountAvailableAsync(int roomTypeId, DateOnly checkIn, DateOnly checkOut) =>
        RoomAvailability.CountAsync(db, roomTypeId, checkIn, checkOut);
}
