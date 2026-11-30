using System.Net;
using ASPHotelM2631.Domain.Constants;
using Xunit;
using static ASPHotelM2631.Tests.Api.BranchApiFixture;

namespace ASPHotelM2631.Tests.Api;

[Trait("Category", "SqlApi")]
public sealed class RoomsApiTests(BranchApiFixture api) : IClassFixture<BranchApiFixture>
{
    [TcFact("TC-SQL-ROOM-001", "Tìm phòng theo số khách, giá và phân trang",
        Pre = "Danh mục phòng mẫu", Steps = "GET /api/rooms | Tìm 3 khách, giá 800000–900000, ở 2 đêm, page=2, pageSize=1.",
        Expected = "200; 2 phòng phù hợp; trang 2 có phòng 202, tổng giá 1700000.")]
    public async Task SearchFilters()
    {
        var result = await api.Get($"/api/rooms?checkIn={Date(45):yyyy-MM-dd}&checkOut={Date(47):yyyy-MM-dd}"
            + "&guests=3&minPrice=800000&maxPrice=900000&page=2&pageSize=1");

        Assert.Equal(2, result.GetProperty("totalItems").GetInt32());
        Assert.Equal(2, result.GetProperty("page").GetInt32());
        Assert.Equal(1, result.GetProperty("pageSize").GetInt32());
        var room = Assert.Single(result.GetProperty("items").EnumerateArray());
        Assert.Equal("202", room.GetProperty("number").GetString());
        Assert.Equal(1_700_000m, room.GetProperty("totalPrice").GetDecimal());
    }

    [TcFact("TC-SQL-ROOM-002", "Từ chối khoảng ngày và bộ lọc sai",
        Pre = "Không cần đăng nhập", Steps = "GET /api/rooms | Tìm với ngày nhận mà thiếu ngày trả, hoặc tìm với minPrice lớn hơn maxPrice.",
        Expected = "400; thông báo đúng cho từng bộ lọc sai.")]
    public async Task SearchValidation()
    {
        await api.Expect(HttpStatusCode.BadRequest, HttpMethod.Get, $"/api/rooms?checkIn={Date(45):yyyy-MM-dd}",
            message: "Cần nhập cả ngày nhận phòng và ngày trả phòng.");
        await api.Expect(HttpStatusCode.BadRequest, HttpMethod.Get, "/api/rooms?minPrice=900000&maxPrice=800000",
            message: "Giá thấp nhất không được lớn hơn giá cao nhất.");
    }

    [TcFact("TC-SQL-ROOM-003", "Xem phòng công khai và ẩn phòng bảo trì",
        Pre = "Có phòng 101 và phòng bảo trì 103", Steps = "GET /api/rooms/{id} | Tra lần lượt ID của phòng 101, 103 và ID không có.",
        Expected = "200 với số phòng 101 và loại Standard; 404 cho hai ID còn lại.")]
    public async Task PublicRoomDetail()
    {
        var room = await api.Get($"/api/rooms/{api.Room101}");
        Assert.Equal("101", room.GetProperty("number").GetString());
        Assert.Equal("Standard", room.GetProperty("roomType").GetProperty("name").GetString());
        await api.Expect(HttpStatusCode.NotFound, HttpMethod.Get, $"/api/rooms/{api.Room103}");
        await api.Expect(HttpStatusCode.NotFound, HttpMethod.Get, "/api/rooms/999999");
    }

    [TcFact("TC-SQL-ROOM-004", "Danh sách loại phòng đang mở bán",
        Pre = "Có Standard, Deluxe, Suite và loại ngừng bán", Steps = "GET /api/room-types | Lấy danh sách loại phòng không dùng token.",
        Expected = "200; chỉ có Standard, Deluxe, Suite theo giá tăng dần.")]
    public async Task ListRoomTypes()
    {
        var types = await api.Get("/api/room-types");
        Assert.Equal(new[] { "Standard", "Deluxe", "Suite" },
            types.EnumerateArray().Select(type => type.GetProperty("name").GetString()));
        Assert.Equal(new[] { 500_000m, 850_000m, 1_500_000m },
            types.EnumerateArray().Select(type => type.GetProperty("pricePerNight").GetDecimal()));
    }

    [TcFact("TC-SQL-ROOM-005", "Chi tiết loại phòng và tồn kho theo ngày",
        Pre = "Standard có 2 phòng hoạt động và 1 bảo trì", Steps = "GET /api/room-types/{id} | Tra Standard không gửi ngày, rồi tra khoảng 2 đêm trong tương lai với 3 khách.",
        Expected = "200; tiện ích có Wi-Fi; lần đầu availability=null; lần sau 2 đêm, giá 1000000, 2 phòng, canAccommodate=false.")]
    public async Task RoomTypeAvailability()
    {
        var path = $"/api/room-types/{api.Standard}";
        var noDates = await api.Get(path);
        Assert.Equal("Standard", noDates.GetProperty("name").GetString());
        Assert.Contains(noDates.GetProperty("amenities").EnumerateArray(), item => item.GetString() == "Wi-Fi");
        Assert.Equal(System.Text.Json.JsonValueKind.Null, noDates.GetProperty("availability").ValueKind);

        var dated = await api.Get($"{path}?checkIn={Date(45):yyyy-MM-dd}&checkOut={Date(47):yyyy-MM-dd}&guests=3");
        var availability = dated.GetProperty("availability");
        Assert.Equal(2, availability.GetProperty("nights").GetInt32());
        Assert.Equal(1_000_000m, availability.GetProperty("totalPrice").GetDecimal());
        Assert.Equal(2, availability.GetProperty("availableRooms").GetInt32());
        Assert.False(availability.GetProperty("canAccommodate").GetBoolean());
    }

    [TcFact("TC-SQL-ROOM-006", "Chi tiết loại phòng sai ngày hoặc không mở bán",
        Pre = "Có loại hoạt động và loại ngừng bán", Steps = "GET /api/room-types/{id} | Tra Standard với ngày trả bằng ngày nhận; tra loại ngừng bán với yêu cầu hợp lệ.",
        Expected = "400 cho ngày sai; 404 cho loại ngừng bán.")]
    public async Task RoomTypeErrors()
    {
        var day = Date(45);
        await api.Expect(HttpStatusCode.BadRequest, HttpMethod.Get,
            $"/api/room-types/{api.Standard}?checkIn={day:yyyy-MM-dd}&checkOut={day:yyyy-MM-dd}",
            message: "Ngày trả phòng phải sau ngày nhận phòng.");
        await api.Expect(HttpStatusCode.NotFound, HttpMethod.Get, $"/api/room-types/{api.Retired}");
    }

    [TcFact("TC-SQL-ROOM-007", "Chi tiết nội bộ chỉ cho nhân viên được phân quyền",
        Pre = "Có token khách và lễ tân; phòng 101 có booking mẫu sắp đến", Steps = "GET /api/staff/rooms/{id} | Tra cùng ID với khách ẩn danh, khách đã đăng nhập và lễ tân; lễ tân tra thêm ID không có.",
        Expected = "401, 403, 200 và 404; phản hồi 200 có phòng 101 và mã BKDEMO1234.")]
    public async Task StaffRoomAccess()
    {
        var path = $"/api/staff/rooms/{api.Room101}";
        await api.Expect(HttpStatusCode.Unauthorized, HttpMethod.Get, path);
        await api.Expect(HttpStatusCode.Forbidden, HttpMethod.Get, path, await api.Token());

        var staff = await api.Token(RoleNames.Receptionist);
        var room = await api.Get(path, staff);
        Assert.Equal("101", room.GetProperty("roomNumber").GetString());
        var stay = Assert.Single(room.GetProperty("upcoming").EnumerateArray());
        Assert.Equal("BKDEMO1234", stay.GetProperty("bookingCode").GetString());
        await api.Expect(HttpStatusCode.NotFound, HttpMethod.Get, "/api/staff/rooms/999999", staff);
    }
}
