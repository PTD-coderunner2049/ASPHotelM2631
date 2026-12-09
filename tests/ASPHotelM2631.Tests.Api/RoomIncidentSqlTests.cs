using System.Net;
using ASPHotelM2631.Application.Common;
using ASPHotelM2631.Application.Rooms;
using ASPHotelM2631.Domain.Constants;
using ASPHotelM2631.Domain.Entities;
using ASPHotelM2631.Infrastructure.Persistence.RoomOperations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Xunit;

namespace ASPHotelM2631.Tests.Api;

[Trait("Category", "SqlApi")]
public sealed class RoomIncidentSqlTests(BranchApiFixture api) : IClassFixture<BranchApiFixture>
{
    [TcFact("TC-SQL-FR5-001", "Đóng đồng thời hai sự cố chặn cùng một phòng", Req = "F56",
        Pre = "Phòng không có khách đang ở và có hai sự cố cần chặn phòng.",
        Steps = "Tạo hai sự cố qua API. Cho hai thao tác xử lý sự cố cùng tới bước ghi SQL, rồi đọc lại sự cố và trạng thái phòng.",
        Expected = "Cả hai sự cố đã đóng. Phòng chuyển từ Maintenance sang Dirty để chờ dọn.")]
    public async Task ConcurrentResolutionsReleaseTheRoom()
    {
        var manager = await api.Token(RoleNames.Manager);
        var path = $"/api/staff/rooms/{api.Room101}/incidents";
        var firstId = await ReportAsync("Rò nước");
        var secondId = await ReportAsync("Hỏng điều hòa");

        var gate = new WaitForBothSaves();
        await using var firstDb = api.OpenDatabase(gate);
        await using var secondDb = api.OpenDatabase(gate);
        var first = new RoomOperationService(new RoomOperationStore(firstDb));
        var second = new RoomOperationService(new RoomOperationStore(secondDb));
        var results = await Task.WhenAll(
            first.ResolveAsync(firstId, new ResolveIncidentRequest("Đã xử lý")),
            second.ResolveAsync(secondId, new ResolveIncidentRequest("Đã xử lý")));
        Assert.All(results, result => Assert.Equal(OpStatus.Ok, result.Status));

        await using var db = api.OpenDatabase();
        var incidents = await db.RoomIncidents.Where(incident => incident.Id == firstId || incident.Id == secondId).ToListAsync();
        Assert.Equal(2, incidents.Count);
        Assert.All(incidents, incident => Assert.NotNull(incident.ResolvedAt));
        var room = await db.Rooms.SingleAsync(room => room.Id == api.Room101);
        Assert.Equal(RoomStatus.Dirty, room.Status);

        async Task<int> ReportAsync(string description)
        {
            using var response = await api.Send(HttpMethod.Post, path, manager, new { description, blocksRoom = true });
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            return (await response.Json()).GetProperty("id").GetInt32();
        }
    }

    private sealed class WaitForBothSaves : SaveChangesInterceptor
    {
        private readonly TaskCompletionSource _bothReady = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _arrivals;

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            // Exercise the ordering where both requests have checked for open incidents before either commits.
            if (Interlocked.Increment(ref _arrivals) == 2)
                _bothReady.TrySetResult();
            // Release the first save if the implementation serializes the two operations.
            if (!_bothReady.Task.IsCompleted)
                await Task.WhenAny(_bothReady.Task, Task.Delay(TimeSpan.FromSeconds(10), cancellationToken));
            cancellationToken.ThrowIfCancellationRequested();
            return result;
        }
    }
}
