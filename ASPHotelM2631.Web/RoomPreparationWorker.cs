using ASPHotelM2631.Infrastructure.Persistence.RoomOperations;

namespace ASPHotelM2631.Web;

public sealed class RoomPreparationWorker(
    IServiceScopeFactory scopes,
    IConfiguration configuration,
    ILogger<RoomPreparationWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Cấu hình nằm ở appsettings: CheckInTime là giờ địa phương của khách sạn,
        // PreparationLeadMinutes là số phút bắt đầu chuẩn bị trước giờ check-in.
        // Có thể chỉnh giờ check-in và khoảng chuẩn bị trong cấu hình Housekeeping.
        var checkInText = configuration["Housekeeping:CheckInTime"];
        var checkInTime = TimeOnly.TryParseExact(checkInText, "HH:mm", out var parsed)
            ? parsed
            : new TimeOnly(14, 0);
        var leadMinutes = configuration.GetValue("Housekeeping:PreparationLeadMinutes", 120);
        var leadTime = TimeSpan.FromMinutes(Math.Clamp(leadMinutes, 0, 720));

        // Worker quét ngay lúc khởi động và sau đó mỗi phút. Job xử lý cả phòng trống 3 ngày
        // lẫn booking online gần giờ đến; CancellationToken giúp dừng sạch khi tắt ứng dụng.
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
                    logger.LogInformation("Processed {Count} room preparation updates.", count);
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
