using System.Net;
using ASPHotelM2631.Domain.Constants;
using Xunit;
using static ASPHotelM2631.Tests.Api.BranchApiFixture;

namespace ASPHotelM2631.Tests.Api;

[Trait("Category", "SqlApi")]
public sealed class BookingsApiTests(BranchApiFixture api) : IClassFixture<BranchApiFixture>
{
    private const string Bookings = "/api/bookings";

    [TcFact("TC-SQL-BOOK-001", "Tạo giữ chỗ rồi đọc từ Location và danh sách",
        Pre = "Khách đăng nhập; Standard còn chỗ", Steps = "POST/GET /api/bookings; GET /api/bookings/{code} | Tạo booking 2 khách, 2 đêm; đọc Location, chi tiết và danh sách.",
        Expected = "201; Location đúng mã; 200 khi đọc; Held, 2 đêm, 2 khách, 500000/đêm, tổng 1000000, hạn giữ ở tương lai.")]
    public async Task CreateAndRead()
    {
        var customer = await api.Token();
        using var response = await api.Send(HttpMethod.Post, Bookings, customer, Stay(api.Standard, 45));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var booking = await response.Json();
        var code = booking.GetProperty("code").GetString();
        Assert.Matches("^BK[A-HJ-NP-Z2-9]{8}$", code!);
        Assert.Equal($"{Bookings}/{code}", response.Headers.Location?.AbsolutePath);
        Assert.Equal("Held", booking.GetProperty("status").GetString());
        Assert.Equal(2, booking.GetProperty("nights").GetInt32());
        Assert.Equal(2, booking.GetProperty("guests").GetInt32());
        Assert.Equal(500_000m, booking.GetProperty("nightlyRate").GetDecimal());
        Assert.Equal(1_000_000m, booking.GetProperty("totalAmount").GetDecimal());
        Assert.True(booking.GetProperty("holdExpiresAt").GetDateTime() > DateTime.UtcNow);

        var found = await api.Get(response.Headers.Location!.AbsolutePath, customer);
        Assert.Equal(code, found.GetProperty("code").GetString());
        Assert.Equal("Held", found.GetProperty("status").GetString());
        var listed = Assert.Single((await api.Get(Bookings, customer)).EnumerateArray());
        Assert.Equal(code, listed.GetProperty("code").GetString());
    }

    [TcFact("TC-SQL-BOOK-002", "Từ chối dữ liệu đặt phòng sai và loại không tồn tại",
        Pre = "Khách đăng nhập; Standard tối đa 2 khách", Steps = "POST /api/bookings | Tạo lần lượt với thiếu ngày trả, 3 khách và ID loại phòng không tồn tại; đọc danh sách.",
        Expected = "400, 400, 404 với thông báo tương ứng; danh sách vẫn rỗng.")]
    public async Task RejectInvalidBookings()
    {
        var customer = await api.Token();
        await api.Expect(HttpStatusCode.BadRequest, HttpMethod.Post, Bookings, customer,
            new { roomTypeId = api.Standard, checkIn = Date(50), guests = 2 },
            "Cần chọn loại phòng, ngày nhận phòng và ngày trả phòng.");
        await api.Expect(HttpStatusCode.BadRequest, HttpMethod.Post, Bookings, customer,
            Stay(api.Standard, 50, 3), "Loại phòng này tối đa 2 khách.");
        await api.Expect(HttpStatusCode.NotFound, HttpMethod.Post, Bookings, customer,
            Stay(999999, 50), "Không tìm thấy loại phòng.");
        Assert.Empty((await api.Get(Bookings, customer)).EnumerateArray());
    }

    [TcFact("TC-SQL-BOOK-003", "Hết chỗ và mở chỗ lại sau khi hủy",
        Pre = "Suite có đúng 1 phòng; hai khách đăng nhập", Steps = "POST /api/bookings; DELETE /api/bookings/{code} | A giữ Suite; B thử cùng khoảng ngày; A hủy; B thử lại.",
        Expected = "201, 409 hết phòng, 204, 201; booking mới thuộc B và có mã khác.")]
    public async Task CapacityReturnsAfterCancel()
    {
        var customerA = await api.Token();
        var customerB = await api.Token();
        var first = await api.CreateHold(customerA, 55, api.Suite);

        await api.Expect(HttpStatusCode.Conflict, HttpMethod.Post, Bookings, customerB, Stay(api.Suite, 55),
            "Loại phòng này đã hết trong khoảng ngày bạn chọn.");
        await api.Expect(HttpStatusCode.NoContent, HttpMethod.Delete, $"{Bookings}/{first}", customerA);
        var second = await api.CreateHold(customerB, 55, api.Suite);
        Assert.NotEqual(first, second);
        var listed = Assert.Single((await api.Get(Bookings, customerB)).EnumerateArray());
        Assert.Equal(second, listed.GetProperty("code").GetString());
    }

    [TcFact("TC-SQL-BOOK-004", "Giới hạn ba lượt giữ chỗ đang hiệu lực",
        Pre = "Khách đăng nhập; Standard còn chỗ", Steps = "POST /api/bookings; GET /api/bookings | Một khách tạo bốn lượt giữ chỗ vào bốn khoảng ngày khác nhau.",
        Expected = "Ba lần 201; lần thứ tư 409 vì giới hạn; danh sách có đúng 3 booking.")]
    public async Task ActiveHoldLimit()
    {
        var customer = await api.Token();
        foreach (var day in new[] { 60, 63, 66 }) await api.CreateHold(customer, day);
        await api.Expect(HttpStatusCode.Conflict, HttpMethod.Post, Bookings, customer, Stay(api.Standard, 69),
            "Bạn đang giữ chỗ 3 đặt phòng chưa thanh toán. Hãy thanh toán hoặc hủy bớt.");
        Assert.Equal(3, (await api.Get(Bookings, customer)).GetArrayLength());
    }

    [TcFact("TC-SQL-BOOK-005", "Khách chỉ được xem và hủy booking của mình",
        Pre = "A có booking; B, A và lễ tân có token", Steps = "GET /api/bookings; GET/DELETE /api/bookings/{code} | B xem danh sách, chi tiết và hủy booking của A; thử xem với lễ tân và ẩn danh; A đọc lại.",
        Expected = "B có danh sách rỗng, nhận 404 khi xem/hủy; lễ tân 403, ẩn danh 401; A vẫn thấy Held.")]
    public async Task BookingOwnership()
    {
        var owner = await api.Token();
        var anotherCustomer = await api.Token();
        var code = await api.CreateHold(owner, 75);
        var path = $"{Bookings}/{code}";

        Assert.Empty((await api.Get(Bookings, anotherCustomer)).EnumerateArray());
        await api.Expect(HttpStatusCode.NotFound, HttpMethod.Get, path, anotherCustomer);
        await api.Expect(HttpStatusCode.NotFound, HttpMethod.Delete, path, anotherCustomer);
        await api.Expect(HttpStatusCode.Forbidden, HttpMethod.Get, path, await api.Token(RoleNames.Receptionist));
        await api.Expect(HttpStatusCode.Unauthorized, HttpMethod.Get, path);
        Assert.Equal("Held", (await api.Get(path, owner)).GetProperty("status").GetString());
    }

    [TcFact("TC-SQL-BOOK-006", "Hủy giữ chỗ và từ chối hủy lần hai",
        Pre = "Khách có giữ chỗ cho ngày tương lai", Steps = "DELETE/GET /api/bookings/{code} | Hủy, xem lại, rồi gửi yêu cầu hủy lần nữa.",
        Expected = "204; GET 200 có Cancelled; lần hủy tiếp theo 409.")]
    public async Task CancelBooking()
    {
        var customer = await api.Token();
        var code = await api.CreateHold(customer, 80);
        var path = $"{Bookings}/{code}";

        await api.Expect(HttpStatusCode.NoContent, HttpMethod.Delete, path, customer);
        Assert.Equal("Cancelled", (await api.Get(path, customer)).GetProperty("status").GetString());
        await api.Expect(HttpStatusCode.Conflict, HttpMethod.Delete, path, customer);
    }

    [TcFact("TC-SQL-BOOK-007", "Thanh toán mô phỏng bị tắt ngoài Development",
        Pre = "Khách có booking Held; ứng dụng chạy Testing", Steps = "POST /api/bookings/{code}/simulated-payment | Gọi mô phỏng thanh toán rồi đọc lại booking.",
        Expected = "404; booking vẫn Held.")]
    public async Task SimulationDisabled()
    {
        var customer = await api.Token();
        var code = await api.CreateHold(customer, 85);
        var path = $"{Bookings}/{code}";

        await api.Expect(HttpStatusCode.NotFound, HttpMethod.Post, $"{path}/simulated-payment", customer);
        Assert.Equal("Held", (await api.Get(path, customer)).GetProperty("status").GetString());
    }
}
