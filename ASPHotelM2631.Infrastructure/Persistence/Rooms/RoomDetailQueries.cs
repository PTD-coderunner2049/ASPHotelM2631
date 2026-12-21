using ASPHotelM2631.Application.Rooms;
using ASPHotelM2631.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace ASPHotelM2631.Infrastructure.Persistence;

public sealed class RoomTypeQueries(AppDbContext db) : IRoomTypeQueries
{
    // F422: đọc RoomTypes bằng Id và IsActive. Loại ngừng bán trả null để API trả 404;
    // AsNoTracking vì đây là truy vấn chỉ đọc cho trang chi tiết công khai.
    public Task<RoomTypeRecord?> GetActiveAsync(int id) =>
        db.RoomTypes.AsNoTracking()
            .Where(t => t.Id == id && t.IsActive)      // loại phòng ngừng bán thì 404
            .Select(t => new RoomTypeRecord(
                t.Id, t.Name, t.Description, t.Amenities, t.ImageUrl, t.MaxGuests, t.BasePrice))
            .FirstOrDefaultAsync();

    // F423: dùng RoomAvailability.CountAsync như bước giữ chỗ; đếm sức chứa
    // theo từng đêm của kỳ ở, kể cả booking online chưa gán phòng vật lý.
    public Task<int> CountAvailableAsync(int roomTypeId, DateOnly checkIn, DateOnly checkOut) =>
        RoomAvailability.CountAsync(db, roomTypeId, checkIn, checkOut);
}
