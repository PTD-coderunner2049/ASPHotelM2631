using ASPHotelM2631.Domain.Entities;
using ASPHotelM2631.Infrastructure.Persistence;
using ASPHotelM2631.Infrastructure.Persistence.Seeding;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ASPHotelM2631.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Xunit;

namespace ASPHotelM2631.Tests.Api;

[Trait("Category", "SqlApi")]
public sealed class DatabaseSchemaTests
{
    [TcFact("TC-SQL-DB-001", "Khởi tạo schema SQL Server từ migrations", Priority = TcMeta.High,
        Pre = "SQL Server có thể tạo cơ sở dữ liệu tạm riêng",
        Steps = "Áp dụng migrations trên cơ sở dữ liệu mới, rồi kiểm tra danh sách migrations còn chờ.",
        Expected = "MigrateAsync hoàn tất thành công, có migrations đã áp dụng và không còn migration chờ.")]
    public async Task ApplyMigrations()
    {
        await using var db = BranchApiFixture.OpenDatabase(BranchApiFixture.NewDatabaseConnectionString());
        try
        {
            await db.Database.MigrateAsync();
            Assert.NotEmpty(await db.Database.GetAppliedMigrationsAsync());
            Assert.Empty(await db.Database.GetPendingMigrationsAsync());
        }
        finally
        {
            await db.Database.EnsureDeletedAsync();
        }
    }

    [TcFact("TC-SQL-DB-002", "Seed phòng và booking mẫu trên SQL Server", Priority = TcMeta.High,
        Pre = "Schema từ model hiện tại trên SQL Server tạm",
        Steps = "Chạy RoomSeeder rồi đọc phòng và booking mẫu.",
        Expected = "Seed thành công; có phòng 101 và một booking đã xác nhận.")]
    public async Task SeedDemoRooms()
    {
        var connectionString = BranchApiFixture.NewDatabaseConnectionString();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<AppDbContext>(options => options.UseSqlServer(connectionString));
        services.AddIdentity<ApplicationUser, IdentityRole>()
            .AddEntityFrameworkStores<AppDbContext>();
        await using var provider = services.BuildServiceProvider();
        await using var db = BranchApiFixture.OpenDatabase(connectionString);
        try
        {
            await db.Database.EnsureCreatedAsync();
            await RoomSeeder.SeedAsync(provider);
            Assert.True(await db.Rooms.AnyAsync(room => room.RoomNumber == "101"));
            var booking = await db.Bookings.SingleAsync(item => item.Code == "BKDEMO1234");
            Assert.Equal(BookingStatus.Confirmed, booking.Status);
        }
        finally
        {
            await db.Database.EnsureDeletedAsync();
        }
    }
}
