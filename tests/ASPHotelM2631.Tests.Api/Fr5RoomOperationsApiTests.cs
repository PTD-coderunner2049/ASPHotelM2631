using System.Net;
using System.Text.Json;
using ASPHotelM2631.Domain.Constants;
using Xunit;

namespace ASPHotelM2631.Tests.Api;

[Trait("Category", "SqlApi")]
public sealed class Fr5RoomOperationsApiTests : Fr5ApiFixture
{
    private const string Board = "/api/staff/rooms/board";
    private const string Cleaning = "/api/housekeeping/rooms";
    private const string Incidents = "/api/staff/incidents";

    [TcFact("TC-SQL-FR5-006", "Bảng tình trạng phòng và khách đến hôm nay",
        Steps = "Đọc bảng với khách và lễ tân | Kiểm tra thứ tự phòng, khách sắp đến và khách đang ở.",
        Expected = "403 cho khách; 200 với phòng 101–105 rồi 201. Phòng 101 có khách đến hôm nay, 104 có BKFR5INHOUSE và ngày trả.", Req = "F54")]
    public async Task BoardShowsActiveRoomsAndBookingContext()
    {
        await Send(HttpMethod.Get, Board, await Token(RoleNames.Customer), expected: HttpStatusCode.Forbidden);
        var staff = await Token(RoleNames.Receptionist);
        var rooms = (await Get(Board, staff)).EnumerateArray().ToArray();
        Assert.Equal(new[] { "101", "102", "103", "104", "105", "201" },
            rooms.Select(room => room.GetProperty("roomNumber").GetString()));
        Assert.True(rooms[0].GetProperty("arrivingToday").GetBoolean());
        Assert.Equal(JsonValueKind.Null, rooms[0].GetProperty("currentBookingCode").ValueKind);
        Assert.False(rooms[3].GetProperty("arrivingToday").GetBoolean());
        Assert.Equal("Occupied", rooms[3].GetProperty("status").GetString());
        Assert.Equal("BKFR5INHOUSE", rooms[3].GetProperty("currentBookingCode").GetString());
        Assert.Equal(Today.AddDays(1), DateOnly.Parse(rooms[3].GetProperty("checkOutDate").GetString()!));
    }

    [TcFact("TC-SQL-FR5-007", "Buồng phòng lọc danh sách và cập nhật trạng thái",
        Steps = "Lễ tân thử xem danh sách và sửa phòng | Buồng phòng xem danh sách rồi lần lượt cập nhật 103 thành Cleaning và Available.",
        Expected = "403 cho lễ tân; buồng phòng thấy 103 Dirty và 201 Cleaning. Sau cập nhật chỉ còn 201, bảng phòng hiển thị 103 Available.", Req = "F55")]
    public async Task CleaningListTracksStatusChanges()
    {
        var reception = await Token(RoleNames.Receptionist);
        var path = $"{Cleaning}/{Room103}/status";
        await Send(HttpMethod.Get, Cleaning, reception, expected: HttpStatusCode.Forbidden);
        await Send(HttpMethod.Put, path, reception, new { status = "Available" }, HttpStatusCode.Forbidden);

        var cleaner = await Token(RoleNames.Housekeeping);
        var rooms = (await Get(Cleaning, cleaner)).EnumerateArray().ToArray();
        Assert.Equal(new[] { "103", "201" }, rooms.Select(room => room.GetProperty("roomNumber").GetString()));
        Assert.Equal(new[] { "Dirty", "Cleaning" }, rooms.Select(room => room.GetProperty("status").GetString()));
        var cleaning = await Send(HttpMethod.Put, path, cleaner, new { status = " Cleaning " });
        Assert.Equal("Cleaning", cleaning.GetProperty("status").GetString());
        await Send(HttpMethod.Put, path, cleaner, new { status = "Available" });
        var remaining = Assert.Single((await Get(Cleaning, cleaner)).EnumerateArray());
        Assert.Equal("201", remaining.GetProperty("roomNumber").GetString());
        Assert.Equal("Available", (await RoomOnBoard(Room103, cleaner)).GetProperty("status").GetString());
    }

    [TcFact("TC-SQL-FR5-008", "Chặn cập nhật trạng thái không hợp lệ",
        Steps = "Buồng phòng gửi trạng thái Occupied cho phòng bẩn, Available cho phòng có khách, bảo trì, ngừng hoạt động và không tồn tại.",
        Expected = "400, 409, 409, 404 và 404. Các phòng đang hoạt động giữ trạng thái ban đầu.", Req = "F55")]
    public async Task CleaningCannotOverwriteOccupiedOrMaintenanceRooms()
    {
        var cleaner = await Token(RoleNames.Housekeeping);
        await Send(HttpMethod.Put, $"{Cleaning}/{Room103}/status", cleaner,
            new { status = "Occupied" }, HttpStatusCode.BadRequest);

        var clean = new { status = "Available" };
        await Send(HttpMethod.Put, $"{Cleaning}/{Room104}/status", cleaner, clean, HttpStatusCode.Conflict);
        await Send(HttpMethod.Put, $"{Cleaning}/{Room105}/status", cleaner, clean, HttpStatusCode.Conflict);
        await Send(HttpMethod.Put, $"{Cleaning}/{Room106}/status", cleaner, clean, HttpStatusCode.NotFound);
        await Send(HttpMethod.Put, $"{Cleaning}/999999/status", cleaner, clean, HttpStatusCode.NotFound);
        Assert.Equal("Dirty", (await RoomOnBoard(Room103, cleaner)).GetProperty("status").GetString());
        Assert.Equal("Occupied", (await RoomOnBoard(Room104, cleaner)).GetProperty("status").GetString());
        Assert.Equal("Maintenance", (await RoomOnBoard(Room105, cleaner)).GetProperty("status").GetString());
    }

    [TcFact("TC-SQL-FR5-009", "Phòng chỉ mở lại sau khi xử lý hết sự cố chặn",
        Steps = "Báo hai sự cố chặn phòng 102 | Lễ tân thử đóng | Quản lý đóng lần lượt rồi thử đóng lại | Xem danh sách mở và lịch sử.",
        Expected = "403 cho lễ tân, 409 khi đóng lại. Phòng 102 bảo trì đến khi đóng sự cố cuối rồi chuyển Dirty, danh sách mở trống và lịch sử có hai sự cố.", Req = "F56")]
    public async Task LastBlockingIncidentReopensVacantRoom()
    {
        var reception = await Token(RoleNames.Receptionist);
        var manager = await Token(RoleNames.Manager);
        var reportPath = $"/api/staff/rooms/{Room102}/incidents";
        var first = await Send(HttpMethod.Post, reportPath, reception, new { description = "  Broken lock  ", blocksRoom = true });
        var second = await Send(HttpMethod.Post, reportPath, reception, new { description = "Water leak", blocksRoom = true });
        Assert.Equal("Broken lock", first.GetProperty("description").GetString());
        Assert.True(first.GetProperty("blocksRoom").GetBoolean());
        await AssertBoardState("Maintenance", 2);

        var firstId = first.GetProperty("id").GetInt32();
        var secondId = second.GetProperty("id").GetInt32();
        var firstResolve = $"{Incidents}/{firstId}/resolve";
        var secondResolve = $"{Incidents}/{secondId}/resolve";
        var resolution = new { resolution = "  Repaired  " };
        await Send(HttpMethod.Post, firstResolve, reception, resolution, HttpStatusCode.Forbidden);
        await Send(HttpMethod.Post, firstResolve, manager, new { resolution = " " }, HttpStatusCode.BadRequest);
        await AssertBoardState("Maintenance", 2);
        var closed = await Send(HttpMethod.Post, firstResolve, manager, resolution);
        Assert.Equal("Repaired", closed.GetProperty("resolution").GetString());
        Assert.Equal(JsonValueKind.String, closed.GetProperty("resolvedAt").ValueKind);
        await AssertBoardState("Maintenance", 1);
        var stillOpen = Assert.Single((await Get(Incidents, reception)).EnumerateArray());
        Assert.Equal(secondId, stillOpen.GetProperty("id").GetInt32());

        await Send(HttpMethod.Post, secondResolve, manager, resolution);
        await Send(HttpMethod.Post, secondResolve, manager, new { resolution = "Overwrite" }, HttpStatusCode.Conflict);
        await AssertBoardState("Dirty", 0);
        Assert.Empty((await Get(Incidents, reception)).EnumerateArray());
        var history = (await Get(Incidents + "?openOnly=false", reception)).EnumerateArray().ToArray();
        Assert.Equal(new[] { firstId, secondId }, history.Select(item => item.GetProperty("id").GetInt32()).Order());
        Assert.All(history, item => Assert.Equal("Repaired", item.GetProperty("resolution").GetString()));

        async Task AssertBoardState(string status, int openIncidents)
        {
            var room = await RoomOnBoard(Room102, reception);
            Assert.Equal(status, room.GetProperty("status").GetString());
            Assert.Equal(openIncidents, room.GetProperty("openIncidents").GetInt32());
        }
    }

    [TcFact("TC-SQL-FR5-010", "Sự cố phòng đang có khách và kiểm tra dữ liệu nhập",
        Steps = "Báo sự cố mô tả rỗng, quá 500 ký tự và phòng ngừng hoạt động | Báo sự cố thường và sự cố chặn phòng 104 | Admin xử lý sự cố chặn.",
        Expected = "400, 400, 404. Sự cố thường giữ Occupied; sự cố chặn chuyển Maintenance; xử lý xong trở về Occupied với một sự cố đang mở.", Req = "F56")]
    public async Task ResolvingBlockingIncidentRestoresOccupiedRoom()
    {
        var staff = await Token(RoleNames.Housekeeping);
        var path = $"/api/staff/rooms/{Room104}/incidents";
        await Send(HttpMethod.Post, path, staff, new { description = " ", blocksRoom = true }, HttpStatusCode.BadRequest);
        await Send(HttpMethod.Post, path, staff, new { description = new string('x', 501), blocksRoom = true }, HttpStatusCode.BadRequest);
        await Send(HttpMethod.Post, $"/api/staff/rooms/{Room106}/incidents", staff,
            new { description = "Broken lock", blocksRoom = true }, HttpStatusCode.NotFound);
        Assert.Empty((await Get(Incidents, staff)).EnumerateArray());

        await Send(HttpMethod.Post, path, staff, new { description = "Missing towel", blocksRoom = false });
        Assert.Equal("Occupied", (await RoomOnBoard(Room104, staff)).GetProperty("status").GetString());
        var incident = await Send(HttpMethod.Post, path, staff, new { description = "Water leak", blocksRoom = true });
        Assert.Equal("Maintenance", (await RoomOnBoard(Room104, staff)).GetProperty("status").GetString());

        var admin = await Token(RoleNames.Admin);
        await Send(HttpMethod.Post, $"{Incidents}/{incident.GetProperty("id").GetInt32()}/resolve", admin,
            new { resolution = "Leak fixed" });
        var room = await RoomOnBoard(Room104, staff);
        Assert.Equal("Occupied", room.GetProperty("status").GetString());
        Assert.Equal(1, room.GetProperty("openIncidents").GetInt32());
    }

    [TcFact("TC-SQL-FR5-011", "Sự cố phòng khác không cản mở lại phòng đã sửa",
        Steps = "Báo mỗi phòng 101 và 102 một sự cố chặn | Xử lý sự cố phòng 102 | Xem bảng phòng và danh sách sự cố mở.",
        Expected = "Phòng 102 chuyển Dirty; phòng 101 vẫn Maintenance và giữ sự cố đang mở.", Req = "F56")]
    public async Task UnrelatedBlockingIncidentDoesNotKeepRoomInMaintenance()
    {
        var manager = await Token(RoleNames.Manager);
        var report = new { description = "Broken lock", blocksRoom = true };
        var unrelated = await Send(HttpMethod.Post, $"/api/staff/rooms/{Room101}/incidents", manager, report);
        var repaired = await Send(HttpMethod.Post, $"/api/staff/rooms/{Room102}/incidents", manager, report);
        await Send(HttpMethod.Post, $"{Incidents}/{repaired.GetProperty("id").GetInt32()}/resolve", manager,
            new { resolution = "Replaced lock" });

        var open = Assert.Single((await Get(Incidents, manager)).EnumerateArray());
        Assert.Equal(unrelated.GetProperty("id").GetInt32(), open.GetProperty("id").GetInt32());
        Assert.Equal("Maintenance", (await RoomOnBoard(Room101, manager)).GetProperty("status").GetString());
        Assert.Equal("Dirty", (await RoomOnBoard(Room102, manager)).GetProperty("status").GetString());
    }
}
