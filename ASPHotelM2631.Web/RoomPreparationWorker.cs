using ASPHotelM2631.Infrastructure.Persistence.RoomOperations;

namespace ASPHotelM2631.Web;

public sealed class RoomPreparationWorker(
    IServiceScopeFactory scopes,
    IConfiguration configuration,
    ILogger<RoomPreparationWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // F551: đây là tác vụ chạy nền, không phải endpoint. Nó tự đổi Rooms.Status
        // để GET /api/housekeeping/rooms thấy phòng cần dọn đúng thời điểm.
        // Cấu hình nằm ở appsettings: CheckInTime là giờ địa phương của khách sạn,
        // PreparationLeadMinutes là số phút bắt đầu chuẩn bị trước giờ check-in.
        // Có thể chỉnh giờ check-in và khoảng chuẩn bị trong cấu hình Housekeeping.
        var checkInText = configuration["Housekeeping:CheckInTime"];
        var checkInTime = TimeOnly.TryParseExact(checkInText, "HH:mm", out var parsed)
            ? parsed
            : new TimeOnly(14, 0);
        var leadMinutes = configuration.GetValue("Housekeeping:PreparationLeadMinutes", 120);
        var leadTime = TimeSpan.FromMinutes(Math.Clamp(leadMinutes, 0, 720));

        // Quét ngay khi app khởi động rồi mỗi phút. Job xét phòng trống 3 ngày và
        // booking online gần giờ nhận phòng; CancellationToken giúp dừng vòng lặp.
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
