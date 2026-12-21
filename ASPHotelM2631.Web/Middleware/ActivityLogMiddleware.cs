using System.Diagnostics;
using System.Security.Claims;
using ASPHotelM2631.Domain.Entities;
using ASPHotelM2631.Infrastructure.Persistence;

namespace ASPHotelM2631.Web.Middleware;

public sealed class ActivityLogMiddleware(
    RequestDelegate next,
    ILogger<ActivityLogMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context, AppDbContext db)
    {
        if (context.Request.Path.StartsWithSegments("/api/activity-logs"))
        {
            await next(context);
            return;
        }

        var stopwatch = Stopwatch.StartNew();
        try
        {
            await next(context);
        }
        finally
        {
            stopwatch.Stop();
            try
            {
                db.ActivityLogs.Add(new ActivityLog
                {
                    UserId = context.User.FindFirstValue("sub")
                        ?? context.User.FindFirstValue(ClaimTypes.NameIdentifier),
                    ActivityType = "Request",
                    ActionName = $"{context.Request.Method} {context.Request.Path}",
                    HttpMethod = context.Request.Method,
                    RequestPath = context.Request.Path.Value ?? "/",
                    StatusCode = context.Response.StatusCode,
                    IpAddress = context.Connection.RemoteIpAddress?.ToString(),
                    UserAgent = context.Request.Headers.UserAgent.ToString() is { Length: > 0 } userAgent
                        ? userAgent[..Math.Min(userAgent.Length, 1024)]
                        : null,
                    DurationMs = stopwatch.ElapsedMilliseconds,
                    CreatedAtUtc = DateTime.UtcNow,
                });
                await db.SaveChangesAsync();
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Unable to persist activity log for {Method} {Path}", context.Request.Method, context.Request.Path);
            }
        }
    }
}
