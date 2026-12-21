using ASPHotelM2631.Application.Common;
using ASPHotelM2631.Domain.Entities;

namespace ASPHotelM2631.Application.Rooms;

public sealed class RoomOperationService(IRoomOperationStore store) : IRoomOperationService
{
    // F541-F544: ngày hôm nay do server tính, không lấy từ request của nhân viên.
    // Store ghép Rooms với booking đang ở, lượt Confirmed đến hôm nay và sự cố mở.
    public Task<IReadOnlyList<RoomBoardItem>> GetBoardAsync() => store.GetBoardAsync(StayRules.Today());
    // Chi tiết nội bộ dùng RoomId; store lấy thêm trạng thái và booking liên quan.
    public Task<RoomOperationDetailDto?> GetDetailAsync(int roomId) => store.GetDetailAsync(roomId);

    // F551: danh sách buồng phòng lấy từ Rooms.Status trong DB.
    // Worker/checkout đánh dấu Dirty; API này chỉ trả Dirty và Cleaning.
    public Task<IReadOnlyList<RoomStatusDto>> GetCleaningListAsync() => store.GetCleaningListAsync();

    // F552-F554: chỉ nhận Dirty, Cleaning hoặc Available; chuỗi khác trả Invalid.
    // Store quyết định chuyển trạng thái nào được phép, bảo vệ Occupied/Maintenance
    // và dùng UPDATE có điều kiện để tránh hai người dọn ghi đè nhau.
    public Task<OpResult<RoomStatusDto>> SetCleaningStatusAsync(int roomId, UpdateRoomStatusRequest request) =>
        request.Status?.Trim() switch
        {
            nameof(RoomStatus.Dirty) => store.SetCleaningStatusAsync(roomId, RoomStatus.Dirty),
            nameof(RoomStatus.Cleaning) => store.SetCleaningStatusAsync(roomId, RoomStatus.Cleaning),
            nameof(RoomStatus.Available) => store.SetCleaningStatusAsync(roomId, RoomStatus.Available),
            _ => Task.FromResult(OpResult<RoomStatusDto>.Invalid("Trạng thái: Dirty, Cleaning hoặc Available."))
        };

    public Task<OpResult<IncidentDto>> ReportAsync(int roomId, ReportIncidentRequest request, string userId)
    {
        // F561: các loại sự cố phổ biến chỉ được chọn từ danh sách cố định;
        // loại "Khác" bắt buộc có mô tả. Loại phổ biến cho phép mô tả null.
        // BlocksRoom quyết định có chuyển phòng sang Maintenance hay chỉ lưu phiếu.
        // Payload cũ chỉ có Description được xem là "Khác" để giữ tương thích API.
        var category = request.Category?.Trim() ?? "Khác";
        var description = request.Description;
        string[] commonCategories =
        [
            "Điều hòa hỏng", "Rò rỉ nước", "Điện hoặc đèn hỏng", "Khóa cửa hỏng",
            "Thiết bị vệ sinh hỏng", "Nội thất hỏng"
        ];
        if (category != "Khác" && !commonCategories.Contains(category))
            return Invalid("Loại sự cố không hợp lệ.");
        if (category == "Khác" && string.IsNullOrWhiteSpace(description))
            return Invalid("Chọn Khác thì phải nhập nội dung báo cáo.");
        return store.ReportAsync(roomId, category, description, request.BlocksRoom, userId, DateTime.UtcNow);
    }

    // F562: openOnly chỉ ảnh hưởng điều kiện truy vấn; đóng phiếu không xóa báo cáo.
    public Task<IReadOnlyList<IncidentDto>> ListIncidentsAsync(bool openOnly) =>
        store.ListIncidentsAsync(openOnly);

    public Task<OpResult<IncidentDto>> ResolveAsync(int incidentId, ResolveIncidentRequest request)
    {
        // F563-F565: phải nhập cách xử lý trước khi đóng phiếu. Store lưu thời điểm
        // xử lý và chỉ mở lại phòng nếu không còn sự cố chặn phòng nào khác.
        var text = request.Resolution?.Trim() ?? "";
        return text.Length is 0 or > 500
            ? Invalid("Cách xử lý phải từ 1 đến 500 ký tự.")
            : store.ResolveAsync(incidentId, text, DateTime.UtcNow);
    }

    private static Task<OpResult<IncidentDto>> Invalid(string message) =>
        Task.FromResult(OpResult<IncidentDto>.Invalid(message));
}
