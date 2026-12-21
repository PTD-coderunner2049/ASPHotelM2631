using ASPHotelM2631.Application.Rooms;

namespace ASPHotelM2631.Application.Bookings;

public sealed class BookingService(IBookingStore store) : IBookingService
{
    public Task<BookingOutcome> CreateAsync(string userId, CreateBookingRequest r)
    {
        // F431: online booking chỉ chọn RoomTypeId, chưa chọn RoomId vật lý.
        // Thiếu loại phòng/ngày hoặc ngày-số khách trái StayRules thì trả Invalid
        // ngay tại service, trước khi chạm vào DB.
        if (r.RoomTypeId <= 0 || r.CheckIn is null || r.CheckOut is null)
            return Task.FromResult(Invalid("Cần chọn loại phòng, ngày nhận phòng và ngày trả phòng."));

        var error = StayRules.Validate(r.CheckIn, r.CheckOut, r.Guests, out var nights);
        if (error is not null) return Task.FromResult(Invalid(error));

        // Kỳ ở và công suất vẫn tính theo đêm; giờ nhận/trả là mốc dự kiến.
        // Giới hạn trả trước 12:00, nhận từ 14:00 để hai booking nối ngày
        // không có thời gian phòng bị chiếm chồng lên nhau và còn thời gian dọn.
        var checkInTime = r.CheckInTime ?? new TimeOnly(14, 0);
        var checkOutTime = r.CheckOutTime ?? new TimeOnly(12, 0);
        if (checkInTime < new TimeOnly(14, 0) || checkInTime > new TimeOnly(23, 0)
            || checkOutTime < new TimeOnly(6, 0) || checkOutTime > new TimeOnly(12, 0))
            return Task.FromResult(Invalid("Giờ nhận phòng phải từ 14:00 đến 23:00; giờ trả phòng từ 06:00 đến 12:00."));

        // Store sẽ khóa loại phòng, đếm công suất từng đêm trong transaction,
        // chụp giá tại lúc đặt và tạo booking Held có thời hạn giữ chỗ.
        return store.CreateHoldAsync(userId,
            new NewBooking(r.RoomTypeId, r.CheckIn.Value, r.CheckOut.Value, r.Guests, nights,
                checkInTime, checkOutTime),
            DateTime.UtcNow);
    }

    // F432: userId đến từ JWT, không phải client gửi trong query/body.
    // Chặn page/pageSize ngoài phạm vi rồi để store lọc theo chủ tài khoản.
    public Task<IReadOnlyList<BookingDto>> ListAsync(string userId, int page, int pageSize) =>
        store.ListAsync(userId, Math.Max(page, 1), Math.Clamp(pageSize, 1, 50), DateTime.UtcNow);

    // Mã đặt phòng được chuẩn hóa trước khi tìm trong danh sách của chủ tài khoản.
    public Task<BookingDto?> GetAsync(string userId, string code) =>
        store.GetAsync(userId, Normalize(code), DateTime.UtcNow);

    // Ngày hiện tại dùng để chặn hủy sau thời hạn; store thực hiện cập nhật có điều kiện.
    public Task<BookingOutcome> CancelAsync(string userId, string code) =>
        store.CancelAsync(userId, Normalize(code), StayRules.Today(), DateTime.UtcNow);

    // Chỉ phục vụ simulated-payment ở Development; thanh toán thật đi qua PaymentService.
    public Task<BookingOutcome> ConfirmAsync(string userId, string code) =>
        store.ConfirmAsync(userId, Normalize(code), DateTime.UtcNow);

    private static string Normalize(string code) => (code ?? "").Trim().ToUpperInvariant();
    private static BookingOutcome Invalid(string message) => new(BookingResultCode.Invalid, Error: message);
}
