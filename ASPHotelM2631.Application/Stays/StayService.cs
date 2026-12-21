using System.Text.RegularExpressions;
using ASPHotelM2631.Application.Common;
using ASPHotelM2631.Application.Rooms;

namespace ASPHotelM2631.Application.Stays;

public sealed class StayService(IStayStore store) : IStayService
{
    private static readonly string[] Methods = ["Cash", "Card", "Transfer"];

    // F51-F53: bỏ khoảng trắng ở status/q trước khi truy vấn Bookings cho lễ tân.
    // Việc lọc và tính số dư trả về nằm ở StayStore.
    public Task<IReadOnlyList<StayDto>> SearchAsync(string? status, string? keyword) =>
        store.SearchAsync(status?.Trim(), keyword?.Trim());

    // Cùng một quy tắc mã booking được dùng ở mọi thao tác lưu trú.
    public Task<OpResult<StayDto>> GetAsync(string code) => store.GetAsync(Normalize(code));

    public Task<OpResult<StayDto>> UpdateGuestAsync(string code, GuestInfoRequest request)
    {
        // F521-F523: chuẩn hóa số giấy tờ, kiểm tra dạng chữ/số và số người dương.
        // Store tiếp tục kiểm tra booking ở trạng thái cho phép và GuestCount không
        // vượt MaxGuests của RoomType trước khi ghi Guest/Booking.
        var id = request.IdNumber?.Trim().ToUpperInvariant() ?? "";
        // CCCD 12 số, CMND 9 số, hoặc hộ chiếu 6-20 chữ và số
        if (!Regex.IsMatch(id, "^[A-Z0-9]{6,20}$"))
            return Invalid("Số CCCD/hộ chiếu phải gồm 6-20 chữ hoặc số.");
        if (request.GuestCount < 1) return Invalid("Số người phải từ 1.");
        if (request.FullName?.Trim().Length > 150 || request.Phone?.Trim().Length > 20)
            return Invalid("Họ tên hoặc số điện thoại quá dài.");

        return store.UpdateGuestAsync(Normalize(code), request with { IdNumber = id });
    }

    // F511-F515: ngày hiện tại lấy từ StayRules của server, không nhận từ client.
    // Store kiểm tra kỳ ở, giấy tờ, phòng Available và lưu trạng thái check-in.
    public Task<OpResult<StayDto>> CheckInAsync(string code, CheckInRequest request) =>
        store.CheckInAsync(Normalize(code), request.RoomId, StayRules.Today(), DateTime.UtcNow);

    public Task<OpResult<StayDto>> CheckOutAsync(string code, CheckOutRequest request)
    {
        // F531-F534: service loại số tiền âm và phương thức lạ trước khi gọi store.
        // Store tự tính số dư từ booking, dịch vụ và payment; CollectedAmount phải khớp.
        if (request.CollectedAmount < 0) return Invalid("Số tiền thu không được âm.");
        var method = request.Method?.Trim() ?? "Cash";
        return Methods.Contains(method)
            ? store.CheckOutAsync(Normalize(code), request.CollectedAmount, method, DateTime.UtcNow)
            : Invalid("Phương thức thanh toán: Cash, Card hoặc Transfer.");
    }

    // F571/F576: ngày trả mới phải có giá trị; store kiểm tra các đêm mới
    // còn công suất, phòng hiện tại không bị trùng lịch và tính thêm tiền.
    public Task<OpResult<StayDto>> ExtendAsync(string code, ExtendStayRequest request) =>
        request.NewCheckOut is { } date
            ? store.ExtendAsync(Normalize(code), date, StayRules.Today())
            : Invalid("Cần nhập ngày trả phòng mới.");

    // F572-F575: RoomId mới đi tới store để kiểm tra cùng loại, sạch và trống;
    // khách đang ở được chuyển Occupied, phòng cũ chuyển Dirty trong một transaction.
    public Task<OpResult<StayDto>> ChangeRoomAsync(string code, ChangeRoomRequest request) =>
        store.ChangeRoomAsync(Normalize(code), request.RoomId, StayRules.Today());

    private static string Normalize(string code) => (code ?? "").Trim().ToUpperInvariant();

    private static Task<OpResult<StayDto>> Invalid(string message) =>
        Task.FromResult(OpResult<StayDto>.Invalid(message));
}
