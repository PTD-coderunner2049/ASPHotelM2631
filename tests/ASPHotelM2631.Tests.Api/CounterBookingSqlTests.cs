using System.Net;
using ASPHotelM2631.Domain.Constants;
using ASPHotelM2631.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Xunit;
using static ASPHotelM2631.Tests.Api.BranchApiFixture;

namespace ASPHotelM2631.Tests.Api;

[Trait("Category", "SqlApi")]
public sealed class CounterBookingSqlTests(BranchApiFixture api) : IClassFixture<BranchApiFixture>
{
    private const string Counter = "/api/reception/bookings";

    [TcFact("TC-SQL-FR3-001", "Cạnh tranh chỗ cuối giữa đặt online và đặt tại quầy", Req = "F32,F33",
        Expected = "Một yêu cầu nhận 201 và yêu cầu còn lại nhận 409 khi chỉ còn một phòng.")]
    public async Task OnlineAndCounterRequestsShareTheLastRoom()
    {
        var staff = await api.Token(RoleNames.Receptionist);
        var customer = await api.Token();
        var guestId = await CreateGuest(staff);
        var availability = $"/api/reception/rooms/availability?checkIn={Date(18):yyyy-MM-dd}&checkOut={Date(20):yyyy-MM-dd}&roomTypeId={api.Suite}";
        var room = Assert.Single((await api.Get(availability, staff)).EnumerateArray());
        var roomId = room.GetProperty("id").GetInt32();
        var requests = await Task.WhenAll(
            api.Send(HttpMethod.Post, "/api/bookings", customer, Stay(api.Suite, 18)),
            api.Send(HttpMethod.Post, Counter, staff, new
            {
                guestId, roomId, checkIn = Date(18), checkOut = Date(20), guestCount = 2, channel = "WalkIn"
            }));
        using var online = requests[0];
        using var counter = requests[1];
        Assert.Single(requests, response => response.StatusCode == HttpStatusCode.Created);
        Assert.Single(requests, response => response.StatusCode == HttpStatusCode.Conflict);
    }

    [TcFact("TC-SQL-FR3-002", "Đặt tại quầy đi tiếp đến check-in và check-out", Req = "F33,F34,F51,F53",
        Expected = "FR5 thấy tiền cọc FR3 và khi trả phòng thu đúng số dư.")]
    public async Task CounterDepositIsIncludedInCheckoutBalance()
    {
        var staff = await api.Token(RoleNames.Receptionist);
        var guestId = await CreateGuest(staff);
        using var created = await api.Send(HttpMethod.Post, Counter, staff, new
        {
            guestId, roomId = api.Room101, checkIn = Date(0), checkOut = Date(1), guestCount = 2, channel = "Phone"
        });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var booking = await created.Json();
        var id = booking.GetProperty("id").GetInt32();
        var staffBooking = $"/api/staff/bookings/{booking.GetProperty("code").GetString()}";
        await api.Expect(HttpStatusCode.OK, HttpMethod.Post, $"{Counter}/{id}/confirm", staff, new { paidAmount = 100_000m });
        await api.Expect(HttpStatusCode.OK, HttpMethod.Put, $"{staffBooking}/guest", staff,
            new { fullName = "Khách tại quầy", phone = "0901234567", idNumber = "012345678901", guestCount = 2 });
        await api.Expect(HttpStatusCode.OK, HttpMethod.Post, $"{staffBooking}/check-in", staff, new { roomId = api.Room101 });
        var checkedIn = await api.Get(staffBooking, staff);
        Assert.Equal(400_000m, checkedIn.GetProperty("balance").GetDecimal());
        await api.Expect(HttpStatusCode.OK, HttpMethod.Post, $"{staffBooking}/check-out", staff,
            new { collectedAmount = 400_000m, method = "Cash" });
        Assert.Equal("CheckedOut", (await api.Get(staffBooking, staff)).GetProperty("status").GetString());
    }

    [TcFact("TC-SQL-FR3-003", "Xác nhận cùng một khoản cọc đồng thời", Req = "F34,F53",
        Pre = "Booking tại quầy Pending, tổng tiền phòng 1.500.000 đ.",
        Steps = "Gửi đồng thời hai yêu cầu xác nhận cọc 100.000 đ, đọc số dư và đối chiếu bản ghi thanh toán.",
        Expected = "Ít nhất một yêu cầu nhận 200; yêu cầu còn lại nhận 200 hoặc 409. Chỉ có một khoản cọc 100.000 đ, số dư là 1.400.000 đ.")]
    public async Task ConcurrentConfirmationRecordsDepositOnce()
    {
        var staff = await api.Token(RoleNames.Receptionist);
        var (id, code, _) = await CreateSuiteBooking(staff, 25);
        var path = $"{Counter}/{id}/confirm";
        var deposit = new { paidAmount = 100_000m };
        var responses = await Task.WhenAll(
            api.Send(HttpMethod.Post, path, staff, deposit),
            api.Send(HttpMethod.Post, path, staff, deposit));
        using var first = responses[0];
        using var second = responses[1];
        Assert.Contains(responses, response => response.StatusCode == HttpStatusCode.OK);
        Assert.All(responses, response => Assert.Contains(response.StatusCode, new[] { HttpStatusCode.OK, HttpStatusCode.Conflict }));

        var stay = await api.Get($"/api/staff/bookings/{code}", staff);
        Assert.Equal("Confirmed", stay.GetProperty("status").GetString());
        Assert.Equal(100_000m, stay.GetProperty("paidAmount").GetDecimal());
        Assert.Equal(1_400_000m, stay.GetProperty("balance").GetDecimal());
        await using var db = api.OpenDatabase();
        var payment = Assert.Single(await db.Payments.Where(payment => payment.BookingId == id).ToListAsync());
        Assert.Equal(("Deposit", "Succeeded", 100_000m), (payment.Type, payment.Status, payment.Amount));
    }

    [TcFact("TC-SQL-FR3-004", "Hủy booking và check-in đồng thời", Req = "F36,F51",
        Pre = "Booking Confirmed, đã cọc 100.000 đ, có CCCD và đến ngày nhận phòng.",
        Steps = "Gửi đồng thời yêu cầu hủy và check-in cho cùng booking. Đọc trạng thái booking, phòng và giao dịch hoàn tiền.",
        Expected = "Một yêu cầu nhận 200, yêu cầu còn lại nhận 409. Booking và phòng khớp với yêu cầu thành công. Không phát sinh hoàn tiền trong ngày nhận.")]
    public async Task ConcurrentCancellationAndCheckInHaveOneWinner()
    {
        var staff = await api.Token(RoleNames.Receptionist);
        var (id, code, roomId) = await CreateSuiteBooking(staff, 0);
        var staffBooking = $"/api/staff/bookings/{code}";
        await api.Expect(HttpStatusCode.OK, HttpMethod.Post, $"{Counter}/{id}/confirm", staff, new { paidAmount = 100_000m });
        await api.Expect(HttpStatusCode.OK, HttpMethod.Put, $"{staffBooking}/guest", staff,
            new { fullName = "Khách tại quầy", phone = "0901234567", idNumber = "012345678901", guestCount = 2 });

        var responses = await Task.WhenAll(
            api.Send(HttpMethod.Post, $"{Counter}/{id}/cancel", staff),
            api.Send(HttpMethod.Post, $"{staffBooking}/check-in", staff, new { roomId }));
        using var cancelled = responses[0];
        using var checkedIn = responses[1];
        Assert.Single(responses, response => response.StatusCode == HttpStatusCode.OK);
        Assert.Single(responses, response => response.StatusCode == HttpStatusCode.Conflict);

        var cancellationWon = cancelled.StatusCode == HttpStatusCode.OK;
        await using var db = api.OpenDatabase();
        var booking = await db.Bookings.SingleAsync(booking => booking.Id == id);
        var room = await db.Rooms.SingleAsync(room => room.Id == roomId);
        Assert.Equal(cancellationWon ? BookingStatus.Cancelled : BookingStatus.CheckedIn, booking.Status);
        Assert.Equal(cancellationWon, booking.CounterCancelledAt.HasValue);
        Assert.Equal(!cancellationWon, booking.ActualCheckIn.HasValue);
        Assert.Equal(cancellationWon ? RoomStatus.Available : RoomStatus.Occupied, room.Status);
        Assert.False(await db.Payments.AnyAsync(payment => payment.BookingId == id && payment.Type == "Refund"));
    }

    [TcFact("TC-SQL-FR3-005", "Gia hạn booking tại quầy vào đêm có giá mùa vụ", Req = "F32,F57",
        Pre = "Suite giá gốc 1.500.000 đ/đêm. Đêm gia hạn có giá mùa vụ 2.000.000 đ.",
        Steps = "Kiểm tra báo giá đêm mùa vụ, đặt một đêm giá gốc, xác nhận rồi gia hạn thêm đêm mùa vụ.",
        Expected = "API gia hạn trả 200, tổng tiền hai đêm bằng 3.500.000 đ.")]
    public async Task ExtensionUsesTheSeasonalRateForTheAddedNight()
    {
        const int daysUntilArrival = 28;
        var extraNight = Date(daysUntilArrival + 1);
        var newCheckOut = extraNight.AddDays(1);
        await using var db = api.OpenDatabase();
        db.SeasonalRates.Add(new SeasonalRate
        {
            RoomTypeId = api.Suite, Start = extraNight, End = extraNight, NightlyRate = 2_000_000m
        });
        await db.SaveChangesAsync();

        var staff = await api.Token(RoleNames.Receptionist);
        var availability = $"/api/reception/rooms/availability?checkIn={extraNight:yyyy-MM-dd}&checkOut={newCheckOut:yyyy-MM-dd}&roomTypeId={api.Suite}";
        var quote = Assert.Single((await api.Get(availability, staff)).EnumerateArray());
        Assert.Equal(2_000_000m, quote.GetProperty("total").GetDecimal());

        var (id, code, _) = await CreateSuiteBooking(staff, daysUntilArrival);
        var original = await api.Get($"{Counter}/{id}", staff);
        Assert.Equal(1_500_000m, original.GetProperty("total").GetDecimal());
        await api.Expect(HttpStatusCode.OK, HttpMethod.Post, $"{Counter}/{id}/confirm", staff, new { paidAmount = 0m });

        using var response = await api.Send(HttpMethod.Post, $"/api/staff/bookings/{code}/extend", staff, new { newCheckOut });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var extended = await response.Json();
        Assert.Equal(3_500_000m, extended.GetProperty("totalAmount").GetDecimal());
    }

    private async Task<(int Id, string Code, int RoomId)> CreateSuiteBooking(string staff, int daysUntilArrival)
    {
        var checkIn = Date(daysUntilArrival);
        var checkOut = checkIn.AddDays(1);
        var guestId = await CreateGuest(staff);
        var availability = $"/api/reception/rooms/availability?checkIn={checkIn:yyyy-MM-dd}&checkOut={checkOut:yyyy-MM-dd}&roomTypeId={api.Suite}";
        var room = Assert.Single((await api.Get(availability, staff)).EnumerateArray());
        var roomId = room.GetProperty("id").GetInt32();
        using var created = await api.Send(HttpMethod.Post, Counter, staff,
            new { guestId, roomId, checkIn, checkOut, guestCount = 2, channel = "Phone" });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var booking = await created.Json();
        return (booking.GetProperty("id").GetInt32(), booking.GetProperty("code").GetString()!, roomId);
    }

    private async Task<int> CreateGuest(string staff)
    {
        using var response = await api.Send(HttpMethod.Post, "/api/reception/guests", staff,
            new { fullName = "Khách tại quầy", phone = "0901234567" });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Json()).GetProperty("id").GetInt32();
    }
}
