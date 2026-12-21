using System.Data;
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
        incident.CreatedAt, incident.ResolvedAt, incident.Resolution, incident.Category);

    // ---------- F54: báº£ng tÃ¬nh tráº¡ng phÃ²ng ----------
    // F541-F544: dựng bảng từ Rooms; truy vấn con lấy booking CheckedIn,
    // lượt Confirmed đến hôm nay và số RoomIncidents chưa xử lý.
    // AsNoTracking vì route này chỉ đọc dữ liệu.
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
                    .Select(booking => new { booking.Code, booking.CheckOutDate, booking.CheckOutTime })
                    .FirstOrDefault(),
                HasArrivalToday = db.Bookings.Any(booking => booking.RoomId == room.Id
                    && booking.Status == BookingStatus.Confirmed
                    && booking.CheckInDate == today),
                ArrivalTime = db.Bookings
                    .Where(booking => booking.RoomId == room.Id
                        && booking.Status == BookingStatus.Confirmed
                        && booking.CheckInDate == today)
                    .Select(booking => (TimeOnly?)booking.CheckInTime)
                    .FirstOrDefault(),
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
            roomData.UnresolvedIncidentCount,
            roomData.ArrivalTime,
            roomData.CurrentStay?.CheckOutTime)).ToList();
    }

    // Chỉ phòng đang hoạt động được trả về; booking sắp tới được đọc theo RoomId đã gán.
    // F54: dùng Room.Id, không phải RoomNumber; chỉ lấy booking Confirmed
    // đã được gán phòng này và sắp theo ngày check-in.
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
    // F551: Dirty có thể đến từ checkout, đổi phòng hoặc worker chuẩn bị phòng.
    // Cleaning là các phòng nhân viên đã bấm bắt đầu dọn nhưng chưa hoàn tất.
    public async Task<IReadOnlyList<RoomStatusDto>> GetCleaningListAsync()
    {
        // API danh sách dọn chỉ trả phòng Dirty và Cleaning; phòng Available chưa tới hạn không xuất hiện.
        var rooms = await db.Rooms.AsNoTracking()
            .Where(room => room.IsActive && (room.Status == RoomStatus.Dirty || room.Status == RoomStatus.Cleaning))
            .OrderBy(room => room.Floor).ThenBy(room => room.RoomNumber)
            .ToListAsync();
        return rooms.Select(Map).ToList();
    }

    // F552-F554: trình tự thông thường Dirty -> Cleaning -> Available.
    // Các UPDATE bên dưới chứa cả trạng thái nguồn trong WHERE; nếu trạng thái
    // đã bị request khác đổi, số dòng sửa bằng 0 và API trả Conflict.
    public async Task<OpResult<RoomStatusDto>> SetCleaningStatusAsync(int roomId, RoomStatus target)
    {
        // Chỉ chuyển Cần dọn -> Đang dọn -> Sạch; không đổi phòng có khách hoặc bảo trì.
        var rooms = db.Rooms
            .Where(room => room.Id == roomId && room.IsActive
                && room.Status != RoomStatus.Occupied && room.Status != RoomStatus.Maintenance);
        // Mỗi nhánh UPDATE kiểm tra trạng thái hiện tại ngay trong SQL để hai nhân viên
        // bấm cùng lúc không thể bỏ qua bước "Đang dọn" hoặc ghi đè trạng thái mới.
        var changed = target switch
        {
            // Buồng phòng vào phòng: Dirty -> Cleaning. Lúc này nút FE đổi thành "Đã dọn".
            RoomStatus.Cleaning => await rooms.Where(room => room.Status == RoomStatus.Dirty)
                .ExecuteUpdateAsync(update => update.SetProperty(room => room.Status, RoomStatus.Cleaning)),
            // Buồng phòng ra khỏi phòng: Cleaning -> Available và bắt đầu lại mốc 3 ngày.
            RoomStatus.Available => await rooms.Where(room => room.Status == RoomStatus.Cleaning)
                .ExecuteUpdateAsync(update => update
                    .SetProperty(room => room.Status, RoomStatus.Available)
                    .SetProperty(room => room.PreparationMarkedForDate, StayRules.Today())),
            // Yêu cầu đánh dấu Dirty thủ công chỉ áp dụng cho phòng trống/đang dọn.
            _ => await rooms.Where(room => room.Status == RoomStatus.Available
                    || room.Status == RoomStatus.Cleaning)
                .ExecuteUpdateAsync(update => update.SetProperty(room => room.Status, RoomStatus.Dirty))
        };

        var room = await db.Rooms.AsNoTracking().FirstOrDefaultAsync(room => room.Id == roomId && room.IsActive);
        if (room is null) return OpResult<RoomStatusDto>.NotFound("KhÃ´ng tÃ¬m tháº¥y phÃ²ng.");
        return changed > 0
            ? OpResult<RoomStatusDto>.Ok(Map(room))
            : OpResult<RoomStatusDto>.Conflict("Trạng thái phòng không phù hợp để cập nhật.");
    }

    // ---------- F56: sá»± cá»‘ phÃ²ng ----------
    // F561: lưu nguyên nội dung báo cáo vào RoomIncidents cùng loại, người báo,
    // thời điểm và BlocksRoom. Chỉ một phiếu chưa xử lý được mở trên mỗi phòng.
    public async Task<OpResult<IncidentDto>> ReportAsync(
        int roomId, string category, string? description, bool blocksRoom, string userId, DateTime now)
    {
        await using var transaction = db.Database.IsRelational()
            ? await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted) : null;

        // Khóa theo phòng để hai nhân viên không tạo hai phiếu mở cùng lúc.
        if (db.Database.IsSqlServer())
            await db.Database.SqlQuery<int>(
                    $"SELECT RoomId AS Value FROM Rooms WITH (UPDLOCK, ROWLOCK) WHERE RoomId = {roomId}")
                .ToListAsync();

        var room = await db.Rooms.FirstOrDefaultAsync(room => room.Id == roomId && room.IsActive);
        if (room is null) return OpResult<IncidentDto>.NotFound("KhÃ´ng tÃ¬m tháº¥y phÃ²ng.");

        // Phiếu đã đóng vẫn giữ trong DB; chỉ ResolvedAt=null chặn báo cáo mới.
        if (await db.RoomIncidents.AnyAsync(incident =>
                incident.RoomId == roomId && incident.ResolvedAt == null))
            return OpResult<IncidentDto>.Conflict(
                "Phòng đã có phiếu sự cố đang mở. Hãy xử lý phiếu đó trước khi báo cáo tiếp.");

        var incident = new RoomIncident
        {
            RoomId = roomId,
            Category = category,
            Description = description,
            BlocksRoom = blocksRoom,
            ReportedByUserId = userId,
            CreatedAt = now
        };
        db.RoomIncidents.Add(incident);
        // Sự cố chặn phòng mới chuyển sang Maintenance; báo cáo thường chỉ được ghi nhận.
        if (blocksRoom) room.Status = RoomStatus.Maintenance;
        await db.SaveChangesAsync();
        if (transaction is not null) await transaction.CommitAsync();

        return OpResult<IncidentDto>.Ok(await FindAsync(incident.Id));
    }

    // Phiếu đã xử lý vẫn lưu trong RoomIncidents và hiện ra khi openOnly=false.
    // F562: openOnly=true thêm điều kiện ResolvedAt=null;
    // false lấy cả phiếu đã xử lý để lễ tân/quản lý xem lại lịch sử.
    public async Task<IReadOnlyList<IncidentDto>> ListIncidentsAsync(bool openOnly) =>
        await db.RoomIncidents.AsNoTracking()
            .Where(incident => !openOnly || incident.ResolvedAt == null)
            .OrderByDescending(incident => incident.CreatedAt)
            .Select(ToDto)
            .ToListAsync();

   
    // Đóng phiếu bằng ResolvedAt/Resolution; nếu phiếu khóa phòng thì xét mở lại phòng.
    // F563-F565: ghi ResolvedAt/Resolution, không xóa báo cáo gốc.
    // Với phiếu BlocksRoom, chỉ mở phòng khi không còn phiếu chặn nào khác;
    // có khách đang ở thì về Occupied, nếu không thì về Dirty để dọn.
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
