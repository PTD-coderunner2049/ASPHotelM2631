using ASPHotelM2631.Application.Rooms;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace ASPHotelM2631.Web.Controllers.Rooms;

/// <summary>API tìm phòng công khai: không cần đăng nhập.</summary>
// Luồng FR41/FR42: query string -> RoomSearchService kiểm tra bộ lọc ->
// RoomQueries đọc Rooms/RoomTypes trong DB; policy public-search giới hạn tần suất gọi.
[ApiController]
[AllowAnonymous]
[EnableRateLimiting("public-search")]
[Route("api")]
public sealed class RoomsController(IRoomSearchService rooms) : ControllerBase
{
    // GET /api/rooms: nhận ngày ở, số khách, loại phòng, khoảng giá và phân trang.
    // Service từ chối bộ lọc sai bằng 400; query DB trả các phòng đang bán phù hợp.
    // Danh sách hiển thị chỉ mang tính tra cứu; lúc đặt store phải kiểm tra lại công suất.
    [HttpGet("rooms")]
    public async Task<IActionResult> Search([FromQuery] RoomSearchRequest request)
    {
        var outcome = await rooms.SearchAsync(request);
        return outcome.Error is null ? Ok(outcome.Data) : BadRequest(new { message = outcome.Error });
    }

    // GET /api/rooms/{id}: id là khóa chính Room.Id trong DB, không phải RoomNumber như 101.
    // Chỉ phòng còn hoạt động và không bảo trì được công khai; không có thì 404.
    [HttpGet("rooms/{id:int}")]
    public async Task<IActionResult> Get(int id)
    {
        var room = await rooms.GetAsync(id);
        return room is null ? NotFound(new { message = "Không tìm thấy phòng." }) : Ok(room);
    }

    // GET /api/room-types: danh mục loại phòng còn bán để FE dựng ô lọc.
    [HttpGet("room-types")]
    public async Task<IActionResult> RoomTypes() => Ok(await rooms.GetRoomTypesAsync());
}
