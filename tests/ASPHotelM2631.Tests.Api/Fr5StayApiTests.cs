using System.Net;
using System.Text.Json;
using ASPHotelM2631.Domain.Constants;
using Xunit;

namespace ASPHotelM2631.Tests.Api;

[Trait("Category", "SqlApi")]
public sealed class Fr5StayApiTests : Fr5ApiFixture
{
    private const string Bookings = "/api/staff/bookings";
    private const string Arrival = Bookings + "/BKFR5ARRIVAL";
    private const string InHouse = Bookings + "/BKFR5INHOUSE";

    [TcFact("TC-SQL-FR5-001", "Tra cứu đặt phòng dành cho lễ tân",
        Steps = "Tìm booking Confirmed bằng số điện thoại với khách ẩn danh, buồng phòng và lễ tân | Lễ tân tra mã không tồn tại.",
        Expected = "401, 403, 200 với BKFR5ARRIVAL, và 404.", Req = "FR5")]
    public async Task SearchBookingsAndEnforceRoles()
    {
        var search = Bookings + "?status=Confirmed&q=0900000101";
        await Send(HttpMethod.Get, search, expected: HttpStatusCode.Unauthorized);
        await Send(HttpMethod.Get, search, await Token(RoleNames.Housekeeping), expected: HttpStatusCode.Forbidden);

        var staff = await Token(RoleNames.Receptionist);
        var booking = Assert.Single((await Get(search, staff)).EnumerateArray());
        Assert.Equal("BKFR5ARRIVAL", booking.GetProperty("code").GetString());
        Assert.Equal("Confirmed", booking.GetProperty("status").GetString());
        Assert.Empty((await Get(Bookings + "?status=CheckedIn&q=0900000101", staff)).EnumerateArray());
        await Send(HttpMethod.Get, Bookings + "/UNKNOWN", staff, expected: HttpStatusCode.NotFound);
    }

    [TcFact("TC-SQL-FR5-002", "Xác thực thông tin khách và nhận phòng",
        Steps = "Check-in khi thiếu giấy tờ | Cập nhật giấy tờ sai và số khách vượt sức chứa | Cập nhật hợp lệ | Thử phòng bẩn, rồi check-in phòng đã gán và lặp lại.",
        Expected = "409, 400, 409, 200, 409, 200 và 409. Booking CheckedIn, phòng 101 Occupied.", Req = "F51,F52")]
    public async Task UpdateGuestBeforeCheckIn()
    {
        var staff = await Token(RoleNames.Receptionist);
        await Send(HttpMethod.Post, Arrival + "/check-in", staff, new { }, HttpStatusCode.Conflict);
        await Send(HttpMethod.Put, Arrival + "/guest", staff,
            new { idNumber = "12", guestCount = 1 }, HttpStatusCode.BadRequest);
        await Send(HttpMethod.Put, Arrival + "/guest", staff,
            new { idNumber = "PASS101", guestCount = 3 }, HttpStatusCode.Conflict);
        var before = await Get(Arrival, staff);
        Assert.Equal("Confirmed", before.GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.Null, before.GetProperty("idNumber").ValueKind);
        Assert.Equal(1, before.GetProperty("guestCount").GetInt32());

        var guest = await Send(HttpMethod.Put, Arrival + "/guest", staff,
            new { fullName = " Updated Guest ", idNumber = " pass101 ", guestCount = 2 });
        Assert.Equal("Updated Guest", guest.GetProperty("guestName").GetString());
        Assert.Equal("PASS101", guest.GetProperty("idNumber").GetString());
        Assert.Equal(2, guest.GetProperty("guestCount").GetInt32());

        await Send(HttpMethod.Post, Arrival + "/check-in", staff,
            new { roomId = Room103 }, HttpStatusCode.Conflict);
        Assert.Equal("Dirty", (await RoomOnBoard(Room103, staff)).GetProperty("status").GetString());
        var stay = await Send(HttpMethod.Post, Arrival + "/check-in", staff, new { });
        Assert.Equal("CheckedIn", stay.GetProperty("status").GetString());
        Assert.Equal(Room101, stay.GetProperty("roomId").GetInt32());
        Assert.Equal(JsonValueKind.String, stay.GetProperty("actualCheckIn").ValueKind);
        Assert.Equal("Occupied", (await RoomOnBoard(Room101, staff)).GetProperty("status").GetString());
        await Send(HttpMethod.Post, Arrival + "/check-in", staff, new { }, HttpStatusCode.Conflict);
    }

    [TcFact("TC-SQL-FR5-003", "Trả phòng và thu đúng số dư",
        Steps = "Checkout với phương thức sai và số tiền thiếu | Thu 1000000 bằng Card và thử checkout lại | Đọc lại booking và bảng phòng.",
        Expected = "400, 409, 200 và 409. Booking CheckedOut, đã thu 1000000, số dư 0, phòng 104 Dirty.", Req = "F53")]
    public async Task CheckOutOnlyWhenExactBalanceIsCollected()
    {
        var staff = await Token(RoleNames.Receptionist);
        await Send(HttpMethod.Post, InHouse + "/check-out", staff,
            new { collectedAmount = 1_000_000, method = "Invalid" }, HttpStatusCode.BadRequest);
        await Send(HttpMethod.Post, InHouse + "/check-out", staff,
            new { collectedAmount = 999_999, method = "Card" }, HttpStatusCode.Conflict);
        var before = await Get(InHouse, staff);
        Assert.Equal("CheckedIn", before.GetProperty("status").GetString());
        Assert.Equal(0m, before.GetProperty("paidAmount").GetDecimal());
        Assert.Equal("Occupied", (await RoomOnBoard(Room104, staff)).GetProperty("status").GetString());

        var payment = new { collectedAmount = 1_000_000, method = "Card" };
        await Send(HttpMethod.Post, InHouse + "/check-out", staff, payment);
        await Send(HttpMethod.Post, InHouse + "/check-out", staff, payment, HttpStatusCode.Conflict);
        var after = await Get(InHouse, staff);
        Assert.Equal("CheckedOut", after.GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.String, after.GetProperty("actualCheckOut").ValueKind);
        Assert.Equal(1_000_000m, after.GetProperty("paidAmount").GetDecimal());
        Assert.Equal(0m, after.GetProperty("balance").GetDecimal());
        Assert.Equal("Dirty", (await RoomOnBoard(Room104, staff)).GetProperty("status").GetString());
    }

    [TcFact("TC-SQL-FR5-004", "Gia hạn lưu trú và tính tiền đêm tăng thêm",
        Steps = "Gia hạn đến ngày trả hiện tại và đến quá 30 đêm | Gia hạn thêm 2 đêm và đọc lại booking.",
        Expected = "409 cho hai ngày sai. Ngày trả tăng 2 đêm, tổng tiền và số dư đều tăng từ 1000000 lên 2000000.", Req = "F57")]
    public async Task ExtendStayRecalculatesTotal()
    {
        var staff = await Token(RoleNames.Receptionist);
        await Send(HttpMethod.Post, InHouse + "/extend", staff,
            new { newCheckOut = Today.AddDays(1) }, HttpStatusCode.Conflict);
        await Send(HttpMethod.Post, InHouse + "/extend", staff,
            new { newCheckOut = Today.AddDays(30) }, HttpStatusCode.Conflict);
        var before = await Get(InHouse, staff);
        Assert.Equal(1_000_000m, before.GetProperty("totalAmount").GetDecimal());
        Assert.Equal(Today.AddDays(1), DateOnly.Parse(before.GetProperty("checkOut").GetString()!));

        var newCheckOut = Today.AddDays(3);
        await Send(HttpMethod.Post, InHouse + "/extend", staff, new { newCheckOut });
        var stay = await Get(InHouse, staff);
        Assert.Equal(newCheckOut, DateOnly.Parse(stay.GetProperty("checkOut").GetString()!));
        Assert.Equal(2_000_000m, stay.GetProperty("totalAmount").GetDecimal());
        Assert.Equal(2_000_000m, stay.GetProperty("balance").GetDecimal());
    }

    [TcFact("TC-SQL-FR5-005", "Đổi phòng cho khách đang lưu trú",
        Steps = "Đổi từ phòng 104 sang phòng 101 trùng lịch và phòng 103 đang bẩn | Đổi sang phòng 102 sạch và trống.",
        Expected = "409, 409 và 200. Booking gán phòng 102 Occupied, phòng 104 Dirty.", Req = "F57")]
    public async Task ChangeRoomRejectsConflictsAndReleasesPreviousRoom()
    {
        var staff = await Token(RoleNames.Receptionist);
        await Send(HttpMethod.Post, InHouse + "/change-room", staff,
            new { roomId = Room101 }, HttpStatusCode.Conflict);
        await Send(HttpMethod.Post, InHouse + "/change-room", staff,
            new { roomId = Room103 }, HttpStatusCode.Conflict);
        Assert.Equal(Room104, (await Get(InHouse, staff)).GetProperty("roomId").GetInt32());
        Assert.Equal("Occupied", (await RoomOnBoard(Room104, staff)).GetProperty("status").GetString());

        await Send(HttpMethod.Post, InHouse + "/change-room", staff, new { roomId = Room102 });
        Assert.Equal(Room102, (await Get(InHouse, staff)).GetProperty("roomId").GetInt32());
        Assert.Equal("Dirty", (await RoomOnBoard(Room104, staff)).GetProperty("status").GetString());
        Assert.Equal("Occupied", (await RoomOnBoard(Room102, staff)).GetProperty("status").GetString());
    }
}
