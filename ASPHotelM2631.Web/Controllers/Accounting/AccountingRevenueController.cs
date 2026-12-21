using ASPHotelM2631.Domain.Constants;
using ASPHotelM2631.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ASPHotelM2631.Web.Controllers.Accounting;

[ApiController]
[Authorize(Roles = $"{RoleNames.Accountant},{RoleNames.Admin}")]
[Route("api/accounting")]
public sealed class AccountingRevenueController(AppDbContext db) : AccountingControllerBase(db)
{
    // GET /api/accounting/revenue?from=...&to=...: báo cáo theo ngày thanh toán.
    // Chỉ lấy Payments Succeeded trong khoảng tối đa 366 ngày; Refund được trừ,
    // kết quả gồm tổng tiền, số giao dịch và tổng từng ngày, không sửa dữ liệu.
    [HttpGet("revenue")]
    public async Task<IActionResult> Revenue(DateOnly? from, DateOnly? to)
    {
        // F761: from/to là ngày do API nhận; mặc định 30 ngày gần đây đến hôm nay.
        // Đổi [from, to] thành [00:00 from, 00:00 ngày sau to) để SQL lấy trọn
        // ngày cuối; từ chối khoảng rỗng hoặc dài hơn 366 ngày.
        var start = (from ?? DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-30))).ToDateTime(TimeOnly.MinValue);
        var end = (to ?? DateOnly.FromDateTime(DateTime.UtcNow)).AddDays(1).ToDateTime(TimeOnly.MinValue);
        if (end <= start || end - start > TimeSpan.FromDays(366))
            return BadRequest(new { message = "Khoảng báo cáo phải từ 1 đến 366 ngày." });
        var rows = await db.Payments.AsNoTracking()
            .Where(item => item.Status == "Succeeded" && item.PaidAt >= start && item.PaidAt < end)
            .Select(item => new { item.PaidAt, item.Amount, item.Type, item.Method })
            .ToListAsync();
        var daily = rows.GroupBy(item => item.PaidAt!.Value.Date)
            .OrderBy(group => group.Key)
            .Select(group => new
            {
                Date = group.Key.ToString("yyyy-MM-dd"),
                Amount = group.Sum(item => item.Type == "Refund" ? -item.Amount : item.Amount)
            });
        // Chỉ Payment Succeeded mới vào báo cáo; Refund được trừ cả tổng và từng ngày.
        // TransactionCount đếm các dòng giao dịch đã chọn, gồm cả dòng hoàn tiền.
        return Ok(new
        {
            From = DateOnly.FromDateTime(start),
            To = DateOnly.FromDateTime(end.AddDays(-1)),
            Total = rows.Sum(item => item.Type == "Refund" ? -item.Amount : item.Amount),
            TransactionCount = rows.Count,
            Daily = daily
        });
    }
}
