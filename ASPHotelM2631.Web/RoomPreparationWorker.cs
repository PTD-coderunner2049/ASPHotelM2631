using ASPHotelM2631.Infrastructure.Persistence.RoomOperations;

namespace ASPHotelM2631.Web;

public sealed class RoomPreparationWorker(
    IServiceScopeFactory scopes,
    IConfiguration configuration,
    ILogger<RoomPreparationWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Có thể chỉnh giờ check-in và khoảng chuẩn bị trong cấu hình Housekeeping.
        var checkInText = configuration["Housekeeping:CheckInTime"];
        var checkInTime = TimeOnly.TryParseExact(checkInText, "HH:mm", out var parsed)
            ? parsed
            : new TimeOnly(14, 0);
        var leadMinutes = configuration.GetValue("Housekeeping:PreparationLeadMinutes", 120);
        var leadTime = TimeSpan.FromMinutes(Math.Clamp(leadMinutes, 0, 720));

        // Chạy ngay khi ứng dụng khởi động rồi kiểm tra lại mỗi phút.
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1));
        do
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var job = scope.ServiceProvider.GetRequiredService<OnlineArrivalPreparationJob>();
                var count = await job.RunAsync(
                    DateTimeOffset.UtcNow, checkInTime, leadTime, stoppingToken);
                if (count > 0)
                    logger.LogInformation("Assigned {Count} online arrivals for room preparation.", count);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception error)
            {
                logger.LogError(error, "Unable to prepare rooms for online arrivals.");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
