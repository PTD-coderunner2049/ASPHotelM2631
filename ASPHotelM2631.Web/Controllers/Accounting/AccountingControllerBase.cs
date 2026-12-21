using System.Security.Claims;
using System.Text.Json;
using ASPHotelM2631.Domain.Entities;
using ASPHotelM2631.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ASPHotelM2631.Web.Controllers.Accounting;

public abstract class AccountingControllerBase(AppDbContext context) : ControllerBase
{
    // FR7: các controller kế toán thao tác trực tiếp AppDbContext/EF Core.
    // Booking là đầu mối; Invoice, ServiceUsage và Payment đều gắn BookingId.
    protected readonly AppDbContext db = context;

    // Chuẩn hóa mã booking do URL truyền vào trước khi đối chiếu cột Code trong DB.
    protected Task<Booking?> FindBookingAsync(string code) =>
        db.Bookings.FirstOrDefaultAsync(item => item.Code == code.Trim().ToUpper());

    protected async Task LockBookingAsync(int bookingId) =>
        // UPDLOCK trên một dòng Bookings dùng chung cho lập/sửa hóa đơn, dịch vụ
        // và thu tiền. Hai request cùng booking phải chạy lần lượt, nên số dư
        // được kiểm tra trên dữ liệu mới nhất trong transaction.
        await db.Database.SqlQuery<int>(
            $"SELECT BookingId AS Value FROM Bookings WITH (UPDLOCK, ROWLOCK) WHERE BookingId = {bookingId}")
            .SingleAsync();

    // Tổng dịch vụ = Quantity * UnitPrice đã chụp lúc sử dụng; IsVoided=true
    // giữ lịch sử nhưng không còn cộng vào hóa đơn.
    protected async Task<decimal> ServiceTotalAsync(int bookingId) =>
        await db.ServiceUsages.Where(item => item.BookingId == bookingId && !item.IsVoided)
            .SumAsync(item => (decimal?)(item.Quantity * item.UnitPrice)) ?? 0m;

    // Số đã thu chỉ tính Payments Succeeded; Type=Refund mang dấu âm.
    // Pending/Failed không làm giảm số dư khách còn phải thanh toán.
    protected async Task<decimal> PaidAsync(int bookingId) =>
        await db.Payments.Where(item => item.BookingId == bookingId && item.Status == "Succeeded")
            .SumAsync(item => (decimal?)(item.Type == "Refund" ? -item.Amount : item.Amount)) ?? 0m;

    protected async Task RefreshInvoiceAsync(int bookingId)
    {
        // Khi ServiceUsage đổi, chỉ làm mới Invoice đã tồn tại. Booking chưa lập
        // hóa đơn vẫn xem được bill tạm tính từ Booking + ServiceUsages.
        var invoice = await db.Invoices.FirstOrDefaultAsync(item => item.BookingId == bookingId);
        if (invoice is null) return;
        invoice.ServiceAmount = await ServiceTotalAsync(bookingId);
        invoice.TotalAmount = invoice.RoomAmount + invoice.ServiceAmount;
        invoice.Status = await PaidAsync(bookingId) >= invoice.TotalAmount
            ? InvoiceStatus.Paid : InvoiceStatus.Issued;
        await db.SaveChangesAsync();
    }

    // AuditLog lưu UserId từ JWT, hành động, thực thể, giá trị cũ/mới dạng JSON.
    // Được gọi trong transaction của action để thay đổi và dấu vết cùng được commit.
    protected async Task AuditAsync(string action, string entity, string id, object? before, object? after)
    {
        db.AuditLogs.Add(new AuditLog
        {
            UserId = User.FindFirstValue("sub"),
            Action = action,
            EntityName = entity,
            EntityId = id,
            OldValues = before is null ? null : JsonSerializer.Serialize(before),
            NewValues = after is null ? null : JsonSerializer.Serialize(after)
        });
        await db.SaveChangesAsync();
    }
}
