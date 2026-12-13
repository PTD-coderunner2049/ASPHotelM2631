using System.Text.RegularExpressions;
using ASPHotelM2631.Application.Common;
using ASPHotelM2631.Application.Rooms;

namespace ASPHotelM2631.Application.Stays;

public sealed class StayService(IStayStore store) : IStayService
{
    private static readonly string[] Methods = ["Cash", "Card", "Transfer"];

    public Task<IReadOnlyList<StayDto>> SearchAsync(string? status, string? keyword) =>
        store.SearchAsync(status?.Trim(), keyword?.Trim());

    public Task<OpResult<StayDto>> GetAsync(string code) => store.GetAsync(Normalize(code));

    public Task<OpResult<StayDto>> UpdateGuestAsync(string code, GuestInfoRequest request)
    {
        // Kiểm tra giấy tờ và số khách tại service; store sẽ kiểm tra trạng thái booking/sức chứa.
        var id = request.IdNumber?.Trim().ToUpperInvariant() ?? "";
        // CCCD 12 số, CMND 9 số, hoặc hộ chiếu 6-20 chữ và số
        if (!Regex.IsMatch(id, "^[A-Z0-9]{6,20}$"))
            return Invalid("Số CCCD/hộ chiếu phải gồm 6-20 chữ hoặc số.");
        if (request.GuestCount < 1) return Invalid("Số người phải từ 1.");
        if (request.FullName?.Trim().Length > 150 || request.Phone?.Trim().Length > 20)
            return Invalid("Họ tên hoặc số điện thoại quá dài.");

        return store.UpdateGuestAsync(Normalize(code), request with { IdNumber = id });
    }

    // Ngày ở lấy theo StayRules; không tin ngày do client tự gửi.
    public Task<OpResult<StayDto>> CheckInAsync(string code, CheckInRequest request) =>
        store.CheckInAsync(Normalize(code), request.RoomId, StayRules.Today(), DateTime.UtcNow);

    public Task<OpResult<StayDto>> CheckOutAsync(string code, CheckOutRequest request)
    {
        // Số tiền và phương thức hợp lệ mới được chuyển xuống store để chốt hóa đơn.
        if (request.CollectedAmount < 0) return Invalid("Số tiền thu không được âm.");
        var method = request.Method?.Trim() ?? "Cash";
        return Methods.Contains(method)
            ? store.CheckOutAsync(Normalize(code), request.CollectedAmount, method, DateTime.UtcNow)
            : Invalid("Phương thức thanh toán: Cash, Card hoặc Transfer.");
    }

    // Store kiểm tra lại công suất/lịch trống khi gia hạn hoặc đổi phòng.
    public Task<OpResult<StayDto>> ExtendAsync(string code, ExtendStayRequest request) =>
        request.NewCheckOut is { } date
            ? store.ExtendAsync(Normalize(code), date, StayRules.Today())
            : Invalid("Cần nhập ngày trả phòng mới.");

    public Task<OpResult<StayDto>> ChangeRoomAsync(string code, ChangeRoomRequest request) =>
        store.ChangeRoomAsync(Normalize(code), request.RoomId, StayRules.Today());

    private static string Normalize(string code) => (code ?? "").Trim().ToUpperInvariant();

    private static Task<OpResult<StayDto>> Invalid(string message) =>
        Task.FromResult(OpResult<StayDto>.Invalid(message));
}
