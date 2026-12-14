using ASPHotelM2631.Application.Rooms;
using ASPHotelM2631.Domain.Entities;

namespace ASPHotelM2631.Application.Bookings;

public sealed class CounterBookingService(ICounterBookingStore bookings, GuestService guests, TimeProvider clock)
{
    public async Task<IReadOnlyList<AvailableRoom>> FindAvailableAsync(DateOnly checkIn, DateOnly checkOut,
        int? roomTypeId, CancellationToken cancellationToken)
    {
        var stay = ValidateStay(checkIn, checkOut);
        if (roomTypeId is <= 0)
            throw Invalid("Mã loại phòng không hợp lệ.");
        var rooms = await bookings.FindAvailableRoomsAsync(stay, roomTypeId, cancellationToken);
        var result = new List<AvailableRoom>();
        foreach (var group in rooms.GroupBy(room => room.RoomTypeId))
        {
            var total = await QuoteAsync(group.First().RoomType, stay, cancellationToken);
            result.AddRange(group.Select(room => new AvailableRoom(room.Id, room.RoomNumber, room.Floor,
                room.RoomTypeId, room.RoomType.Name, total)));
        }
        return result.OrderBy(room => room.Number).ThenBy(room => room.Id).ToArray();
    }

    public async Task<BookingDetails> GetAsync(int id, CancellationToken cancellationToken)
    {
        var booking = await RequireBookingAsync(id, cancellationToken);
        var (paid, refund) = await bookings.PaymentAmountsAsync(id, cancellationToken);
        return Describe(booking, paid, refund ?? (booking.CounterCancelledAt is not null ? 0m : null));
    }

    public Task<Page<BookingDetails>> SearchAsync(BookingSearch search, CancellationToken cancellationToken)
    {
        ValidatePage(search.Page, search.PageSize);
        if (search.Status is { } status && !Enum.IsDefined(status))
            throw Invalid("Trạng thái đặt phòng không hợp lệ.");
        if (search.From.HasValue != search.To.HasValue)
            throw Invalid("Cần nhập cả hai mốc thời gian tìm kiếm.");
        if (search.From is { } from && search.To is { } to && (from == default || to <= from))
            throw Invalid("Ngày kết thúc phải sau ngày bắt đầu.");
        return bookings.FindBookingsAsync(search with { Search = search.Search?.Trim() }, cancellationToken);
    }

    public async Task<BookingDetails> CreateAsync(BookingInput input, string userId, CancellationToken cancellationToken)
    {
        // Lễ tân chọn phòng cụ thể, khóa loại phòng rồi kiểm tra trùng lịch trong giao dịch.
        var (stay, source) = ValidateInput(input);
        var booking = await bookings.SaveBookingAsync(async token =>
        {
            var guest = await guests.GetGuestAsync(input.GuestId, token);
            var room = await RequireRoomAsync(input.RoomId, token);
            await bookings.LockRoomTypesAsync(room.RoomTypeId, null, token);
            await EnsureBookableAsync(room, stay, input.GuestCount, null, token);
            var reservation = new Booking
            {
                Guest = guest,
                GuestId = guest.GuestId,
                Status = BookingStatus.Pending,
                CreatedAt = clock.GetUtcNow().UtcDateTime,
                CounterCreatedByUserId = userId
            };
            await SetStayAsync(reservation, room, stay, input.GuestCount, source, token);
            bookings.Add(reservation);
            return reservation;
        }, cancellationToken);
        return Describe(booking, 0, null);
    }

    public Task<BookingDetails> AmendAsync(int id, BookingInput input, CancellationToken cancellationToken)
    {
        // Khi đổi ngày/phòng, tính lại giá và không cho tổng mới thấp hơn tiền đã thu.
        var (stay, source) = ValidateInput(input);
        return bookings.SaveBookingAsync(async token =>
        {
            var booking = await RequireBookingAsync(id, token);
            EnsureAmendable(booking);
            var guest = await guests.GetGuestAsync(input.GuestId, token);
            var room = await RequireRoomAsync(input.RoomId, token);
            await bookings.LockRoomTypesAsync(room.RoomTypeId, booking.RoomTypeId, token);
            var (paid, _) = await bookings.PaymentAmountsAsync(id, token);
            if (booking.RoomId != room.Id || booking.CheckInDate != stay.CheckIn || booking.CheckOutDate != stay.CheckOut)
            {
                await EnsureBookableAsync(room, stay, input.GuestCount, id, token);
                await SetStayAsync(booking, room, stay, input.GuestCount, source, token);
                if (booking.TotalAmount < paid)
                    throw Conflict("Giá mới thấp hơn số tiền đã ghi nhận.");
            }
            else
            {
                ValidateCapacity(room, input.GuestCount);
                booking.GuestCount = input.GuestCount;
                booking.Source = source;
            }
            booking.GuestId = guest.GuestId;
            booking.Guest = guest;
            return Describe(booking, paid, null);
        }, cancellationToken);
    }

    public Task<BookingDetails> ConfirmAsync(int id, decimal paidAmount, CancellationToken cancellationToken)
    {
        // Chênh lệch tiền đã thu được ghi thành khoản Deposit bằng tiền mặt.
        if (paidAmount < 0 || decimal.Round(paidAmount, 2) != paidAmount)
            throw Invalid("Số tiền đã thu không hợp lệ.");
        return bookings.SaveBookingAsync(async token =>
        {
            var booking = await RequireBookingAsync(id, token);
            await bookings.LockRoomTypesAsync(booking.RoomTypeId, null, token);
            var (paid, _) = await bookings.PaymentAmountsAsync(id, token);
            if (booking.Status == BookingStatus.Confirmed && paid == paidAmount)
                return Describe(booking, paid, null);
            if (booking.Status != BookingStatus.Pending)
                throw Conflict("Chỉ có thể xác nhận đặt phòng đang chờ.");
            if (paidAmount > booking.TotalAmount || paidAmount < paid)
                throw Invalid("Số tiền đã thu phải nằm trong tổng tiền phòng và không thấp hơn số đã ghi nhận.");
            await EnsureBookableAsync(booking.Room!, new Stay(booking.CheckInDate, booking.CheckOutDate),
                booking.GuestCount, id, token);
            if (paidAmount > paid)
                bookings.Add(CreatePayment(booking, "Deposit", paidAmount - paid, "Succeeded", "D"));
            booking.Status = BookingStatus.Confirmed;
            return Describe(booking, paidAmount, null);
        }, cancellationToken);
    }

    // Hủy tại quầy tính tiền hoàn theo mốc 24 giờ trước giờ nhận phòng.
    public Task<BookingDetails> CancelAsync(int id, CancellationToken cancellationToken) =>
        bookings.SaveBookingAsync(async token =>
        {
            var booking = await RequireBookingAsync(id, token);
            await bookings.LockRoomTypesAsync(booking.RoomTypeId, null, token);
            var (paid, refund) = await bookings.PaymentAmountsAsync(id, token);
            if (booking.Status == BookingStatus.Cancelled)
                return Describe(booking, paid, refund ?? (booking.CounterCancelledAt is null ? null : 0m));
            EnsureAmendable(booking);
            var now = clock.GetUtcNow();
            var checkIn = new DateTimeOffset(booking.CheckInDate.ToDateTime(new TimeOnly(14, 0)), TimeSpan.FromHours(7));
            var amount = checkIn - now >= TimeSpan.FromHours(24) ? Math.Max(paid, 0) : 0m;
            if (amount > 0)
                bookings.Add(CreatePayment(booking, "Refund", amount, "Pending", "R"));
            booking.Status = BookingStatus.Cancelled;
            booking.CancelReason = "Lễ tân hủy đặt phòng";
            booking.CounterCancelledAt = now;
            return Describe(booking, paid, amount);
        }, cancellationToken);

    private Payment CreatePayment(Booking booking, string type, decimal amount, string status, string suffix)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        return new Payment
        {
            BookingId = booking.Id,
            Amount = amount,
            Type = type,
            Status = status,
            Method = "Cash",
            TxnRef = booking.Code + "-FR3-" + suffix,
            CreatedAt = now,
            PaidAt = status == "Succeeded" ? now : null
        };
    }

    private async Task SetStayAsync(Booking booking, Room room, Stay stay, int count, string source, CancellationToken token)
    {
        // Giá chốt theo từng đêm có áp dụng SeasonalRate, rồi lưu vào booking.
        booking.RoomId = room.Id;
        booking.Room = room;
        booking.RoomTypeId = room.RoomTypeId;
        booking.RoomType = room.RoomType;
        booking.CheckInDate = stay.CheckIn;
        booking.CheckOutDate = stay.CheckOut;
        booking.GuestCount = count;
        booking.Source = source;
        booking.NightlyRate = room.RoomType.BasePrice;
        booking.TotalAmount = await QuoteAsync(room.RoomType, stay, token);
    }

    private async Task<decimal> QuoteAsync(RoomType type, Stay stay, CancellationToken token)
    {
        var rates = await bookings.ReadRatesAsync(type.Id, stay, token);
        var total = 0m;
        for (var night = stay.CheckIn; night < stay.CheckOut; night = night.AddDays(1))
            total += rates.FirstOrDefault(rate => rate.Start <= night && rate.End >= night)?.NightlyRate ?? type.BasePrice;
        return total;
    }

    private async Task EnsureBookableAsync(Room room, Stay stay, int guestsCount, int? exceptBooking, CancellationToken token)
    {
        ValidateCapacity(room, guestsCount);
        if (!room.IsActive || !room.RoomType.IsActive || room.Status == RoomStatus.Maintenance ||
            await bookings.IsRoomBlockedAsync(room.Id, stay, exceptBooking, token))
            throw Conflict("Phòng hoặc loại phòng không còn chỗ trong khoảng ngày đã chọn.");
    }

    private static void ValidateCapacity(Room room, int count)
    {
        if (count > room.RoomType.MaxGuests)
            throw Invalid($"Loại phòng này tối đa {room.RoomType.MaxGuests} khách.");
    }

    private async Task<Room> RequireRoomAsync(int id, CancellationToken token) =>
        await bookings.FindRoomAsync(id, token) ?? throw new BookingException(BookingFailure.NotFound, "Không tìm thấy phòng.");

    private async Task<Booking> RequireBookingAsync(int id, CancellationToken token) =>
        await bookings.FindBookingAsync(id, token) ?? throw new BookingException(BookingFailure.NotFound, "Không tìm thấy đặt phòng tại quầy.");

    private static void EnsureAmendable(Booking booking)
    {
        if (booking.Status is not (BookingStatus.Pending or BookingStatus.Confirmed))
            throw Conflict("Trạng thái hiện tại không cho phép sửa hoặc hủy đặt phòng.");
    }

    private (Stay Stay, string Source) ValidateInput(BookingInput input)
    {
        if (input.GuestId <= 0 || input.RoomId <= 0 || input.GuestCount <= 0)
            throw Invalid("Cần chọn khách, phòng và số khách hợp lệ.");
        var source = input.Channel?.Trim();
        if (string.Equals(source, Booking.WalkInSource, StringComparison.OrdinalIgnoreCase))
            return (ValidateStay(input.CheckIn, input.CheckOut), Booking.WalkInSource);
        if (string.Equals(source, Booking.PhoneSource, StringComparison.OrdinalIgnoreCase))
            return (ValidateStay(input.CheckIn, input.CheckOut), Booking.PhoneSource);
        throw Invalid("Kênh đặt phòng phải là WalkIn hoặc Phone.");
    }

    private Stay ValidateStay(DateOnly checkIn, DateOnly checkOut)
    {
        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime.AddHours(7));
        if (checkIn < today || checkOut <= checkIn || checkOut.DayNumber - checkIn.DayNumber > StayRules.MaxNights)
            throw Invalid($"Kỳ ở phải bắt đầu từ hôm nay và dài từ 1 đến {StayRules.MaxNights} đêm.");
        return new Stay(checkIn, checkOut);
    }

    internal static void ValidatePage(int number, int size)
    {
        if (size is < 1 or > 100 || number < 1 || number > int.MaxValue / size)
            throw Invalid("Trang phải từ 1 và kích thước trang từ 1 đến 100.");
    }

    private static BookingException Invalid(string message) => new(BookingFailure.Invalid, message);
    private static BookingException Conflict(string message) => new(BookingFailure.Conflict, message);

    internal static BookingDetails Describe(Booking booking, decimal paid, decimal? refund) =>
        new(booking.Id, booking.GuestId, booking.Guest.FullName, booking.RoomId!.Value, booking.Room!.RoomNumber,
            booking.CheckInDate, booking.CheckOutDate, booking.GuestCount, booking.Source, booking.Status.ToString(),
            booking.TotalAmount, paid, refund, booking.CounterCancelledAt, booking.Code);
}
