using ASPHotelM2631.Domain.Constants;
using ASPHotelM2631.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ASPHotelM2631.Web.Controllers.Accounting;

[ApiController]
[Authorize(Roles = $"{RoleNames.Receptionist},{RoleNames.Admin}")]
[Route("api/accounting")]
public sealed class AccountingRevenueController(AppDbContext db) : AccountingControllerBase(db)
{
    [HttpGet("revenue")]
    public async Task<IActionResult> Revenue(DateOnly? from, DateOnly? to)
    {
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
