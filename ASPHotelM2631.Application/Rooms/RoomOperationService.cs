using ASPHotelM2631.Application.Common;
using ASPHotelM2631.Domain.Entities;

namespace ASPHotelM2631.Application.Rooms;

public sealed class RoomOperationService(IRoomOperationStore store) : IRoomOperationService
{
    public Task<IReadOnlyList<RoomBoardItem>> GetBoardAsync() => store.GetBoardAsync(StayRules.Today());
    public Task<RoomOperationDetailDto?> GetDetailAsync(int roomId) => store.GetDetailAsync(roomId);

    public Task<IReadOnlyList<RoomStatusDto>> GetCleaningListAsync() => store.GetCleaningListAsync();

    // Buồng phòng chỉ được gửi ba trạng thái này; store ngăn ghi đè phòng đang ở/bảo trì.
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
        // BlocksRoom quyết định sự cố có đưa phòng sang Maintenance hay không.
        // Payload cũ chỉ có Description được xem là loại "Khác" để không làm hỏng API cũ.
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

    public Task<IReadOnlyList<IncidentDto>> ListIncidentsAsync(bool openOnly) =>
        store.ListIncidentsAsync(openOnly);

    public Task<OpResult<IncidentDto>> ResolveAsync(int incidentId, ResolveIncidentRequest request)
    {
        // Store chỉ mở lại phòng khi không còn sự cố chặn phòng nào khác.
        var text = request.Resolution?.Trim() ?? "";
        return text.Length is 0 or > 500
            ? Invalid("Cách xử lý phải từ 1 đến 500 ký tự.")
            : store.ResolveAsync(incidentId, text, DateTime.UtcNow);
    }

    private static Task<OpResult<IncidentDto>> Invalid(string message) =>
        Task.FromResult(OpResult<IncidentDto>.Invalid(message));
}
