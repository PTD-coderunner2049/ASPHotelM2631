using System.Security.Claims;
using ASPHotelM2631.Application.Rooms;
using ASPHotelM2631.Domain.Constants;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ASPHotelM2631.Web.Controllers.Rooms;

[ApiController]
[Authorize(Roles = Staff)]
[Route("api")]
// Luồng FR54-FR56: route nhân viên -> RoomOperationService kiểm tra input/quyền ->
// RoomOperationStore đọc/ghi Rooms và RoomIncidents. Role cụ thể được giới hạn thêm từng route.
public sealed class RoomOperationsController(IRoomOperationService rooms) : ControllerBase
{
    private const string Staff =
        $"{RoleNames.Receptionist},{RoleNames.Housekeeping},{RoleNames.Manager},{RoleNames.Admin}";
    private const string Cleaners = $"{RoleNames.Housekeeping},{RoleNames.Manager},{RoleNames.Admin}";
    private const string Resolvers = $"{RoleNames.Receptionist},{RoleNames.Manager},{RoleNames.Admin}";

    // GET /api/staff/rooms/board: ghép trạng thái phòng với booking đang ở,
    // lượt đã xác nhận đến hôm nay và số phiếu sự cố chưa xử lý.
    [HttpGet("staff/rooms/board")]
    public async Task<IActionResult> Board() => Ok(await rooms.GetBoardAsync());

    // GET /api/staff/rooms/{id}: chi tiết nội bộ theo Room.Id và các lượt sắp tới
    // đã được gán đúng phòng đó; không trả phòng ngừng hoạt động.
    [HttpGet("staff/rooms/{id:int}")]
    public async Task<IActionResult> Detail(int id)
    {
        var room = await rooms.GetDetailAsync(id);
        return room is null ? NotFound(new { message = "Không tìm thấy phòng." }) : Ok(room);
    }

    // GET /api/housekeeping/rooms: chỉ nhóm Cleaners được xem danh sách Dirty/Cleaning.
    // Phòng Available chưa tới hạn dọn không xuất hiện trong kết quả này.
    [Authorize(Roles = Cleaners)]
    [HttpGet("housekeeping/rooms")]
    public async Task<IActionResult> CleaningList() => Ok(await rooms.GetCleaningListAsync());

    [Authorize(Roles = Cleaners)]
    [HttpPut("housekeeping/rooms/{id:int}/status")]
    // PUT /api/housekeeping/rooms/{id}/status: FE gửi Cleaning khi bắt đầu dọn,
    // Available khi dọn xong. Store chỉ cho chuyển trạng thái hợp lệ và cập nhật có điều kiện
    // ngay trong SQL để hai nhân viên không ghi đè kết quả của nhau.
    public async Task<IActionResult> SetStatus(int id, UpdateRoomStatusRequest request) =>
        this.ToActionResult(await rooms.SetCleaningStatusAsync(id, request));

    // POST /api/staff/rooms/{id}/incidents: lưu phiếu sự cố cùng loại, mô tả tùy chọn,
    // người báo và cờ BlocksRoom. Nếu phòng đã có phiếu mở, store trả Conflict;
    // phiếu chặn phòng sẽ chuyển phòng sang Maintenance.
    [HttpPost("staff/rooms/{id:int}/incidents")]
    public async Task<IActionResult> Report(int id, ReportIncidentRequest request) =>
        this.ToActionResult(await rooms.ReportAsync(id, request, User.FindFirstValue("sub")!));

    // GET /api/staff/incidents: openOnly=true chỉ lấy phiếu chưa đóng.
    // openOnly=false lấy cả phiếu đã xử lý vì nội dung báo cáo vẫn nằm trong DB.
    [HttpGet("staff/incidents")]
    public async Task<IActionResult> Incidents([FromQuery] bool openOnly = true) =>
        Ok(await rooms.ListIncidentsAsync(openOnly));

    // POST /api/staff/incidents/{id}/resolve: Resolvers ghi cách xử lý và thời điểm đóng phiếu.
    // Store chỉ mở lại phòng Maintenance khi không còn sự cố chặn phòng nào đang mở.
    [Authorize(Roles = Resolvers)]
    [HttpPost("staff/incidents/{id:int}/resolve")]
    public async Task<IActionResult> Resolve(int id, ResolveIncidentRequest request) =>
        this.ToActionResult(await rooms.ResolveAsync(id, request));
}
