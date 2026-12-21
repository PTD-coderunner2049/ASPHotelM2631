using System.Data;
using ASPHotelM2631.Domain.Entities;
using ASPHotelM2631.Domain.Constants;
using ASPHotelM2631.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ASPHotelM2631.Web.Controllers.Accounting;

[ApiController]
[Authorize(Roles = $"{RoleNames.Accountant},{RoleNames.Admin}")]
[Route("api/accounting")]
public sealed class AccountingServicesController(AppDbContext db) : AccountingControllerBase(db)
{
    // POST /api/accounting/bookings/{code}/services: chỉ thêm khi khách CheckedIn.
    // Đọc giá dịch vụ hiện tại rồi chụp UnitPrice vào ServiceUsage; sau đó tính lại
    // Invoice nếu đã lập và ghi AuditLog trong cùng transaction.
    [HttpPost("bookings/{code}/services")]
    public async Task<IActionResult> AddService(string code, UsageRequest request)
    {
        // Chỉ CheckedIn mới dùng dịch vụ. Kiểm tra Quantity và Service.IsActive,
        // chụp UnitPrice vào ServiceUsage để giá danh mục thay đổi sau này không
        // sửa hóa đơn cũ. Invoice/AuditLog được cập nhật trong cùng transaction.
        if (request.Quantity < 1 || request.Quantity > 100)
            return BadRequest(new { message = "Số lượng dịch vụ phải từ 1 đến 100." });
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
        var booking = await FindBookingAsync(code);
        if (booking is null) return NotFound(new { message = "Không tìm thấy booking." });
        await LockBookingAsync(booking.Id);
        await db.Entry(booking).ReloadAsync();
        if (booking.Status != BookingStatus.CheckedIn)
            return Conflict(new { message = "Chỉ ghi dịch vụ khi khách đang lưu trú." });
        var service = await db.Services.FindAsync(request.ServiceId);
        if (service is null || !service.IsActive)
            return NotFound(new { message = "Không tìm thấy dịch vụ đang hoạt động." });
        var usage = new ServiceUsage
        {
            BookingId = booking.Id,
            ServiceId = service.ServiceId,
            Quantity = request.Quantity,
            UnitPrice = service.UnitPrice
        };
        db.ServiceUsages.Add(usage);
        await db.SaveChangesAsync();
        // Nếu hóa đơn đã tồn tại, cộng lại tiền dịch vụ và trạng thái thanh toán ngay.
        await RefreshInvoiceAsync(booking.Id);
        await AuditAsync("ServiceUsage.Add", "ServiceUsage", usage.ServiceUsageId.ToString(), null,
            new { usage.ServiceId, usage.Quantity, usage.UnitPrice });
        await transaction.CommitAsync();
        return Ok(new { usage.ServiceUsageId, usage.Quantity, usage.UnitPrice });
    }

    // DELETE /api/accounting/services/{id}: đánh dấu IsVoided, không xóa dòng khỏi DB.
    // Chỉ hủy trước check-out và khi tổng Invoice sau hủy vẫn >= số đã thanh toán;
    // tính lại Invoice và lưu AuditLog để xem được lịch sử thay đổi.
    [HttpDelete("services/{id:int}")]
    public async Task<IActionResult> VoidService(int id)
    {
        // F75: hủy mềm bằng IsVoided thay vì DELETE để giữ lịch sử tính tiền.
        // Chỉ cho khi CheckedIn và tổng mới >= đã thu; sau đó làm mới Invoice,
        // ghi AuditLog trước khi commit.
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
        var usage = await db.ServiceUsages
            .Include(item => item.Booking)
            .FirstOrDefaultAsync(item => item.ServiceUsageId == id);
        if (usage is null) return NotFound(new { message = "Không tìm thấy dịch vụ đã dùng." });
        await LockBookingAsync(usage.BookingId);
        await db.Entry(usage.Booking).ReloadAsync();
        await db.Entry(usage).ReloadAsync();
        if (usage.IsVoided) return Conflict(new { message = "Dịch vụ đã được hủy." });
        if (usage.Booking.Status != BookingStatus.CheckedIn)
            return Conflict(new { message = "Chỉ điều chỉnh dịch vụ trước khi check-out." });
        var invoice = await db.Invoices.AsNoTracking()
            .FirstOrDefaultAsync(item => item.BookingId == usage.BookingId);
        if (invoice is not null)
        {
            var newTotal = invoice.TotalAmount - usage.Quantity * usage.UnitPrice;
            if (newTotal < await PaidAsync(usage.BookingId))
                return Conflict(new { message = "Hủy dịch vụ sẽ làm hóa đơn thấp hơn số đã thanh toán." });
        }
        var old = new { usage.IsVoided };
        usage.IsVoided = true;
        await db.SaveChangesAsync();
        await RefreshInvoiceAsync(usage.BookingId);
        await AuditAsync("ServiceUsage.Void", "ServiceUsage", id.ToString(), old,
            new { usage.IsVoided });
        await transaction.CommitAsync();
        return NoContent();
    }
}
