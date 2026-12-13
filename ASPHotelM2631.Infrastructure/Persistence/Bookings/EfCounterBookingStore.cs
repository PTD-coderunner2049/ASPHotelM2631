using System.Data;
using ASPHotelM2631.Application.Bookings;
using ASPHotelM2631.Domain.Entities;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace ASPHotelM2631.Infrastructure.Persistence.Bookings;

public sealed class EfCounterBookingStore(AppDbContext db) : ICounterBookingStore, IGuestStore
{
    private IQueryable<Booking> CounterBookings => db.Bookings
        .Where(booking => booking.Source == Booking.WalkInSource || booking.Source == Booking.PhoneSource);

    public async Task<IReadOnlyList<Room>> FindAvailableRoomsAsync(Stay stay, int? roomTypeId,
        CancellationToken cancellationToken)
    {
        // Loại phòng trùng booking đã gán RoomId, rồi kiểm tra cả công suất loại phòng.
        var conflicts = Occupying(stay, null);
        var rooms = await db.Rooms.AsNoTracking().Include(room => room.RoomType)
            .Where(room => room.IsActive && room.RoomType.IsActive && room.Status != RoomStatus.Maintenance
                && (roomTypeId == null || room.RoomTypeId == roomTypeId)
                && !conflicts.Any(booking => booking.RoomId == room.Id))
            .ToListAsync(cancellationToken);
        var result = new List<Room>();
        foreach (var group in rooms.GroupBy(room => room.RoomTypeId))
        {
            if (await RoomAvailability.CountAsync(db, group.Key, stay.CheckIn, stay.CheckOut,
                    cancellationToken: cancellationToken) > 0)
                result.AddRange(group);
        }
        return result;
    }

    public Task<Room?> FindRoomAsync(int id, CancellationToken cancellationToken) =>
        db.Rooms.Include(room => room.RoomType).SingleOrDefaultAsync(room => room.Id == id, cancellationToken);

    public async Task<bool> IsRoomBlockedAsync(int roomId, Stay stay, int? exceptBooking,
        CancellationToken cancellationToken)
    {
        // Một phòng bị chặn nếu trùng lịch riêng hoặc loại phòng đã hết công suất.
        if (await Occupying(stay, exceptBooking).AnyAsync(booking => booking.RoomId == roomId, cancellationToken))
            return true;
        var roomTypeId = await db.Rooms.Where(room => room.Id == roomId)
            .Select(room => room.RoomTypeId).SingleAsync(cancellationToken);
        return await RoomAvailability.CountAsync(db, roomTypeId, stay.CheckIn, stay.CheckOut,
            exceptBooking, cancellationToken) <= 0;
    }

    public Task<Booking?> FindBookingAsync(int id, CancellationToken cancellationToken) =>
        CounterBookings.Include(booking => booking.Room).ThenInclude(room => room!.RoomType)
            .Include(booking => booking.Guest).SingleOrDefaultAsync(booking => booking.Id == id, cancellationToken);

    public async Task<Page<BookingDetails>> FindBookingsAsync(BookingSearch search, CancellationToken cancellationToken)
    {
        var query = CounterBookings.AsNoTracking();
        if (search.Status is { } status)
            query = query.Where(booking => booking.Status == status);
        if (search.From is { } from && search.To is { } to)
            query = query.Where(booking => booking.CheckInDate < to && from < booking.CheckOutDate);
        if (!string.IsNullOrEmpty(search.Search))
        {
            var keyword = search.Search;
            var id = int.TryParse(keyword, out var bookingId) ? bookingId : 0;
            query = query.Where(booking => booking.Id == id || booking.Code.Contains(keyword)
                || booking.Guest.FullName.Contains(keyword) || booking.Guest.Phone.Contains(keyword)
                || booking.Room!.RoomNumber.Contains(keyword));
        }
        var total = await query.CountAsync(cancellationToken);
        var rows = await query.OrderByDescending(booking => booking.CheckInDate).ThenByDescending(booking => booking.Id)
            .Skip((search.Page - 1) * search.PageSize).Take(search.PageSize)
            .Select(booking => new
            {
                Booking = booking, Guest = booking.Guest, Room = booking.Room,
                Paid = db.Payments.Where(payment => payment.BookingId == booking.Id && payment.Status == "Succeeded")
                    .Sum(payment => payment.Type == "Refund" ? -payment.Amount : payment.Amount),
                Refund = db.Payments.Where(payment => payment.BookingId == booking.Id && payment.Type == "Refund"
                    && payment.TxnRef == booking.Code + "-FR3-R").Select(payment => (decimal?)payment.Amount).FirstOrDefault()
            }).ToListAsync(cancellationToken);
        var items = rows.Select(row => new BookingDetails(row.Booking.Id, row.Booking.GuestId, row.Guest.FullName,
            row.Booking.RoomId!.Value, row.Room!.RoomNumber, row.Booking.CheckInDate, row.Booking.CheckOutDate,
            row.Booking.GuestCount, row.Booking.Source, row.Booking.Status.ToString(), row.Booking.TotalAmount,
            row.Paid, row.Refund ?? (row.Booking.CounterCancelledAt is not null ? 0m : null),
            row.Booking.CounterCancelledAt, row.Booking.Code)).ToList();
        return new Page<BookingDetails>(items, total, search.Page, search.PageSize);
    }

    public async Task<(decimal Paid, decimal? Refund)> PaymentAmountsAsync(int bookingId,
        CancellationToken cancellationToken)
    {
        var amounts = await db.Payments.Where(payment => payment.BookingId == bookingId)
            .Select(payment => new { payment.Status, payment.Type, payment.Amount, payment.TxnRef })
            .ToListAsync(cancellationToken);
        var paid = amounts.Where(payment => payment.Status == "Succeeded")
            .Sum(payment => payment.Type == "Refund" ? -payment.Amount : payment.Amount);
        var refund = amounts.FirstOrDefault(payment => payment.Type == "Refund"
            && payment.TxnRef.EndsWith("-FR3-R", StringComparison.Ordinal))?.Amount;
        return (paid, refund);
    }

    public async Task<IReadOnlyList<SeasonalRate>> ReadRatesAsync(int roomTypeId, Stay stay,
        CancellationToken cancellationToken) =>
        await db.SeasonalRates.AsNoTracking()
            .Where(rate => rate.RoomTypeId == roomTypeId && rate.Start < stay.CheckOut && rate.End >= stay.CheckIn)
            .OrderByDescending(rate => rate.Start).ThenByDescending(rate => rate.Id).ToListAsync(cancellationToken);

    public Task<Guest?> FindGuestAsync(int id, CancellationToken cancellationToken) =>
        db.Guests.SingleOrDefaultAsync(guest => guest.GuestId == id, cancellationToken);

    public async Task<Page<GuestDetails>> FindGuestsAsync(string? search, int page, int pageSize,
        CancellationToken cancellationToken)
    {
        var query = db.Guests.AsNoTracking();
        if (!string.IsNullOrEmpty(search))
            query = query.Where(guest => guest.FullName.Contains(search) || guest.Phone.Contains(search)
                || guest.Email.Contains(search));
        var total = await query.CountAsync(cancellationToken);
        var items = await query.OrderBy(guest => guest.FullName).ThenBy(guest => guest.GuestId)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(guest => new GuestDetails(guest.GuestId, guest.FullName, guest.Phone,
                guest.Email == "" ? null : guest.Email)).ToListAsync(cancellationToken);
        return new Page<GuestDetails>(items, total, page, pageSize);
    }

    public void Add(Booking booking)
    {
        booking.Code = BookingStore.NewCode();
        db.Bookings.Add(booking);
    }

    public void Add(Payment payment) => db.Payments.Add(payment);
    public void Add(Guest guest) => db.Guests.Add(guest);
    public Task SaveAsync(CancellationToken cancellationToken) => db.SaveChangesAsync(cancellationToken);

    public async Task LockRoomTypesAsync(int roomTypeId, int? previousRoomTypeId, CancellationToken cancellationToken)
    {
        // Khóa theo thứ tự Id cố định khi đổi loại phòng để giảm nguy cơ deadlock.
        if (!db.Database.IsSqlServer()) return;
        var first = Math.Min(roomTypeId, previousRoomTypeId ?? roomTypeId);
        var second = Math.Max(roomTypeId, previousRoomTypeId ?? roomTypeId);
        await LockAsync(first, cancellationToken);
        if (second != first)
            await LockAsync(second, cancellationToken);
    }

    private Task<List<int>> LockAsync(int typeId, CancellationToken cancellationToken) =>
        db.Database.SqlQuery<int>(
            $"SELECT RoomTypeId AS Value FROM RoomTypes WITH (UPDLOCK, ROWLOCK) WHERE RoomTypeId = {typeId}")
            .ToListAsync(cancellationToken);

    public async Task<T> SaveBookingAsync<T>(Func<CancellationToken, Task<T>> change, CancellationToken cancellationToken)
    {
        // Thao tác booking tại quầy lưu trong một giao dịch; lỗi cạnh tranh thành HTTP conflict.
        await using var tx = db.Database.IsRelational()
            ? await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken) : null;
        try
        {
            var result = await change(cancellationToken);
            await SaveAsync(cancellationToken);
            if (tx is not null)
                await tx.CommitAsync(cancellationToken);
            return result;
        }
        catch (Exception error) when (error is DbUpdateConcurrencyException ||
            error.GetBaseException() is SqlException { Number: 1205 or 2601 or 2627 })
        {
            throw new BookingException(BookingFailure.Conflict, "Dữ liệu đặt phòng vừa thay đổi. Vui lòng tải lại và thử lại.");
        }
    }

    private IQueryable<Booking> Occupying(Stay stay, int? exceptBooking) =>
        db.Bookings.Occupying(DateTime.UtcNow).Where(booking => (exceptBooking == null || booking.Id != exceptBooking)
            && booking.CheckInDate < stay.CheckOut && stay.CheckIn < booking.CheckOutDate);
}
