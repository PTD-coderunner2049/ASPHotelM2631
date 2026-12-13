using ASPHotelM2631.Domain.Entities;
using ASPHotelM2631.Infrastructure.Persistence;
using ASPHotelM2631.Infrastructure.Persistence.Seeding;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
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

    [TcFact("TC-SQL-DB-003", "Nâng cấp database trước FR3 có dữ liệu", Req = "FR3", Priority = TcMeta.High,
        Pre = "SQL Server tạm có schema ngay trước migration FR3, với booking và thanh toán mẫu.",
        Steps = "Tạo booking và thanh toán trên schema cũ, áp dụng migration FR3 rồi đọc lại dữ liệu bằng model hiện tại.",
        Expected = "Không còn migration chờ. Giữ booking Confirmed, tổng tiền 500.000 đ, khách đã đặt và giao dịch thành công 100.000 đ.")]
    public async Task UpgradeToFr3PreservesBookingsAndPayments()
    {
        const string beforeFr3 = "20261207194417_AddServiceInvoiceAudit";
        const string fr3 = "20261208170341_AlignCounterBookingWithSharedModel";
        await using var db = BranchApiFixture.OpenDatabase(BranchApiFixture.NewDatabaseConnectionString());
        try
        {
            await db.GetService<IMigrator>().MigrateAsync(beforeFr3);
            Assert.Contains(fr3, await db.Database.GetPendingMigrationsAsync());
            await db.Database.ExecuteSqlRawAsync("""
                INSERT INTO RoomTypes (Name, BasePrice, MaxGuests, Amenities, IsActive)
                VALUES (N'Standard', 500000, 2, N'', 1);
                DECLARE @roomTypeId int = CONVERT(int, SCOPE_IDENTITY());

                INSERT INTO Guests (FullName, Email, Phone, CreatedAt)
                VALUES (N'Khách trước FR3', N'legacy@example.test', N'0901234567', SYSUTCDATETIME());
                DECLARE @guestId int = CONVERT(int, SCOPE_IDENTITY());

                INSERT INTO Bookings (Code, GuestId, RoomTypeId, CheckInDate, CheckOutDate,
                    NightlyRate, TotalAmount, GuestCount, Status, Source, CreatedAt)
                VALUES (N'BKLEGACY01', @guestId, @roomTypeId, '20270101', '20270102',
                    500000, 500000, 2, N'Confirmed', N'Online', SYSUTCDATETIME());
                DECLARE @bookingId int = CONVERT(int, SCOPE_IDENTITY());

                INSERT INTO Payments (BookingId, Amount, Type, Method, Status, TxnRef, CreatedAt, PaidAt)
                VALUES (@bookingId, 100000, N'Payment', N'Card', N'Succeeded', N'LEGACY-TEST', SYSUTCDATETIME(), SYSUTCDATETIME());
                """);

            await db.Database.MigrateAsync();
            Assert.Empty(await db.Database.GetPendingMigrationsAsync());
            var booking = await db.Bookings.Include(item => item.Guest).SingleAsync(item => item.Code == "BKLEGACY01");
            Assert.Equal(("Online", BookingStatus.Confirmed, 500_000m), (booking.Source, booking.Status, booking.TotalAmount));
            Assert.Equal("legacy@example.test", booking.Guest.Email);
            Assert.Null(booking.CounterCancelledAt);
            Assert.Null(booking.CounterCreatedByUserId);
            var payment = await db.Payments.SingleAsync(item => item.BookingId == booking.Id);
            Assert.Equal(("LEGACY-TEST", "Succeeded", 100_000m), (payment.TxnRef, payment.Status, payment.Amount));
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
            var roomsByFloor = await db.Rooms.GroupBy(room => room.Floor)
                .Select(group => new { Floor = group.Key, Count = group.Count() })
                .ToListAsync();
            Assert.Equal(9, roomsByFloor.Count);
            Assert.Equal(Enumerable.Range(1, 9), roomsByFloor.Select(group => group.Floor).Order());
            Assert.All(roomsByFloor, group => Assert.Equal(5, group.Count));
            var booking = await db.Bookings.SingleAsync(item => item.Code == "BKDEMO1234");
            Assert.Equal(BookingStatus.Confirmed, booking.Status);
            await RoomSeeder.SeedAsync(provider);
            Assert.Equal(45, await db.Rooms.CountAsync());
        }
        finally
        {
            await db.Database.EnsureDeletedAsync();
        }
    }
}
