using System.Security.Claims;
using ASPHotelM2631.Domain.Constants;
using ASPHotelM2631.Domain.Entities;
using ASPHotelM2631.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ASPHotelM2631.Web.Controllers;

public sealed record CreateActivityLogRequest(
    string ActivityType,
    string ActionName,
    string HttpMethod,
    string RequestPath,
    int StatusCode = 200,
    string? IpAddress = null,
    string? UserAgent = null,
    long DurationMs = 0);

public sealed record ActivityLogResponse(
    long ActivityLogId,
    string? UserId,
    string ActivityType,
    string ActionName,
    string HttpMethod,
    string RequestPath,
    int StatusCode,
    string? IpAddress,
    string? UserAgent,
    long DurationMs,
    DateTime CreatedAtUtc);

[ApiController]
[Route("api")]
public sealed class ActivityLogsController(AppDbContext db) : ControllerBase
{
    [HttpPost("activity-logs")]
    [Authorize]
    public async Task<ActionResult<ActivityLogResponse>> Create(CreateActivityLogRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.HttpMethod) || string.IsNullOrWhiteSpace(request.RequestPath))
            return BadRequest(new { message = "HttpMethod và RequestPath là bắt buộc." });

        var log = new ActivityLog
        {
            UserId = User.FindFirstValue("sub") ?? User.FindFirstValue(ClaimTypes.NameIdentifier),
            ActivityType = string.IsNullOrWhiteSpace(request.ActivityType) ? "Request" : request.ActivityType.Trim()[..Math.Min(request.ActivityType.Trim().Length, 32)],
            ActionName = string.IsNullOrWhiteSpace(request.ActionName) ? $"{request.HttpMethod} {request.RequestPath}" : request.ActionName.Trim()[..Math.Min(request.ActionName.Trim().Length, 256)],
            HttpMethod = request.HttpMethod.Trim().ToUpperInvariant()[..Math.Min(request.HttpMethod.Trim().Length, 16)],
            RequestPath = request.RequestPath.Trim()[..Math.Min(request.RequestPath.Trim().Length, 2048)],
            StatusCode = request.StatusCode,
            IpAddress = request.IpAddress,
            UserAgent = request.UserAgent,
            DurationMs = Math.Max(0, request.DurationMs),
            CreatedAtUtc = DateTime.UtcNow,
        };
        db.ActivityLogs.Add(log);
        await db.SaveChangesAsync(cancellationToken);
        return StatusCode(StatusCodes.Status201Created, ToResponse(log));
    }

    [HttpGet("admin/activity-logs")]
    [Authorize(Roles = RoleNames.Admin + ",Manager")]
    public async Task<ActionResult<IReadOnlyList<ActivityLogResponse>>> List(
        [FromQuery] string? userId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        CancellationToken cancellationToken = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 200);
        var query = db.ActivityLogs.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(userId)) query = query.Where(log => log.UserId == userId);
        var logs = await query.OrderByDescending(log => log.CreatedAtUtc)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        return Ok(logs.Select(ToResponse).ToList());
    }

    private static ActivityLogResponse ToResponse(ActivityLog log) =>
        new(log.ActivityLogId, log.UserId, log.ActivityType, log.ActionName, log.HttpMethod, log.RequestPath, log.StatusCode,
            log.IpAddress, log.UserAgent, log.DurationMs, log.CreatedAtUtc);
}
