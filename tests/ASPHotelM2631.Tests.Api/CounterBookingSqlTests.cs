using System.Net;
using ASPHotelM2631.Domain.Constants;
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

    private async Task<int> CreateGuest(string staff)
    {
        using var response = await api.Send(HttpMethod.Post, "/api/reception/guests", staff,
            new { fullName = "Khách tại quầy", phone = "0901234567" });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Json()).GetProperty("id").GetInt32();
    }
}
