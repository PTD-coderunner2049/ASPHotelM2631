using ASPHotelM2631.Domain.Entities;
using ASPHotelM2631.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ASPHotelM2631.Infrastructure.Persistence.Seeding;

/// <summary>
/// Extra development scenarios for reception, housekeeping, payments and accounting.
/// Fixed demo keys make startup safe to repeat without replacing edited records.
/// </summary>
public static class DemoScenarioSeeder
{
    public static async Task SeedAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var provider = scope.ServiceProvider;
        var db = provider.GetRequiredService<AppDbContext>();
        var users = provider.GetRequiredService<UserManager<ApplicationUser>>();
        var receptionist = await users.FindByNameAsync("letan@hotel.test");
        var housekeeper = await users.FindByNameAsync("buongphong@hotel.test");
        var now = DateTime.UtcNow;
        var today = DateOnly.FromDateTime(now.AddHours(7));

        var rooms = await db.Rooms.Include(room => room.RoomType)
            .Where(room => new[] { "103", "105", "202", "203", "204", "205", "303", "304", "305", "401", "402" }.Contains(room.RoomNumber))
            .ToDictionaryAsync(room => room.RoomNumber);
        var types = await db.RoomTypes.ToDictionaryAsync(type => type.Name);
        var catalog = await db.Services.ToDictionaryAsync(service => service.Name);

        var guests = new Dictionary<string, Guest>();
        foreach (var (key, name, phone) in new[]
        {
            ("AN", "Nguyễn Thị An", "0900000011"),
            ("BINH", "Trần Quốc Bình", "0900000012"),
            ("CHI", "Lê Minh Chi", "0900000013"),
            ("DUNG", "Phạm Hải Dũng", "0900000014"),
            ("HA", "Võ Thu Hà", "0900000015"),
            ("KHANH", "Đặng Gia Khánh", "0900000016"),
            ("LINH", "Bùi Ngọc Linh", "0900000017")
        })
        {
            var marker = $"DEMO-SCENARIO-{key}";
            guests[key] = await db.Guests.SingleOrDefaultAsync(guest => guest.IdNumber == marker)
                ?? db.Guests.Add(new Guest
                {
                    FullName = name, Phone = phone, Email = $"{key.ToLowerInvariant()}@example.test",
                    IdNumber = marker, CreatedAt = now.AddDays(-30)
                }).Entity;
        }
        await db.SaveChangesAsync();

        // Unassigned online bookings and assigned counter bookings exercise different room flows.
        var scenarios = new[]
        {
            new Scenario("BKSCN00001", "AN", "Standard", null, 0, 2, 1, BookingStatus.Pending, "Online"),
            new Scenario("BKSCN00002", "BINH", "Deluxe", null, 12, 14, 2, BookingStatus.Held, "Online"),
            new Scenario("BKSCN00003", "CHI", "Standard", "105", 0, 2, 2, BookingStatus.Confirmed, "Online"),
            new Scenario("BKSCN00004", "DUNG", "Deluxe", "202", 7, 10, 2, BookingStatus.Confirmed, "Online"),
            new Scenario("BKSCN00005", "HA", "Suite", "303", -1, 2, 2, BookingStatus.CheckedIn, "WalkIn"),
            new Scenario("BKSCN00006", "KHANH", "Suite", "304", -2, 1, 3, BookingStatus.CheckedIn, "Phone"),
            new Scenario("BKSCN00007", "LINH", "Deluxe", "203", -7, -3, 1, BookingStatus.CheckedOut, "Online"),
            new Scenario("BKSCN00008", "AN", "Deluxe", "204", -10, -5, 2, BookingStatus.CheckedOut, "WalkIn"),
            new Scenario("BKSCN00009", "BINH", "Standard", null, 15, 17, 1, BookingStatus.Cancelled, "Online"),
            new Scenario("BKSCN00010", "CHI", "Deluxe", "205", 3, 5, 2, BookingStatus.Pending, "Phone"),
            new Scenario("BKSCN00011", "DUNG", "Standard", "401", 1, 4, 2, BookingStatus.Confirmed, "WalkIn"),
            new Scenario("BKSCN00012", "HA", "Suite", null, 5, 7, 2, BookingStatus.Pending, "Online"),
            new Scenario("BKSCN00013", "KHANH", "Standard", null, 20, 22, 1, BookingStatus.Held, "Online")
        };

        var bookings = new Dictionary<string, Booking>();
        foreach (var scenario in scenarios)
        {
            var existing = await db.Bookings.SingleOrDefaultAsync(booking => booking.Code == scenario.Code);
            if (existing is not null)
            {
                bookings[scenario.Code] = existing;
                continue;
            }

            var type = types[scenario.Type];
            var checkIn = today.AddDays(scenario.StartOffset);
            var checkOut = today.AddDays(scenario.EndOffset);
            var createdAt = now.AddDays(Math.Min(scenario.StartOffset - 1, -1));
            var booking = new Booking
            {
                Code = scenario.Code,
                Guest = guests[scenario.Guest],
                RoomType = type,
                Room = scenario.RoomNumber is null ? null : rooms[scenario.RoomNumber],
                CheckInDate = checkIn,
                CheckOutDate = checkOut,
                GuestCount = scenario.GuestCount,
                NightlyRate = type.BasePrice,
                TotalAmount = type.BasePrice * (checkOut.DayNumber - checkIn.DayNumber),
                Status = scenario.Status,
                Source = scenario.Source,
                CreatedAt = createdAt,
                HoldExpiresAt = scenario.Status == BookingStatus.Held ? now.AddMinutes(scenario.Code == "BKSCN00013" ? -30 : 15) : null,
                ActualCheckIn = scenario.Status is BookingStatus.CheckedIn or BookingStatus.CheckedOut ? HotelTimeUtc(checkIn, 14) : null,
                ActualCheckOut = scenario.Status == BookingStatus.CheckedOut ? HotelTimeUtc(checkOut, 11) : null,
                CancelReason = scenario.Status == BookingStatus.Cancelled ? "Khách thay đổi lịch trình" : null,
                CounterCreatedByUserId = scenario.Source is "WalkIn" or "Phone" ? receptionist?.Id : null
            };
            db.Bookings.Add(booking);
            bookings[scenario.Code] = booking;
        }
        await db.SaveChangesAsync();

        await SeedPaymentsAsync(db, bookings, now);
        await SeedServicesAsync(db, bookings, catalog, now);
        await SeedInvoicesAsync(db, bookings, now);
        await SeedRoomOperationsAsync(db, rooms, housekeeper?.Id, now, today);
        await SeedSeasonalRatesAsync(db, types, bookings["BKSCN00003"].CheckInDate);
        await db.SaveChangesAsync();
    }

    private static async Task SeedPaymentsAsync(AppDbContext db, IReadOnlyDictionary<string, Booking> bookings, DateTime now)
    {
        var payments = new[]
        {
            new PaymentSeed("BKSCN00002", "Deposit", "VNPay", "Pending", 500_000, "TXN-SCN-0002", null, null),
            new PaymentSeed("BKSCN00003", "Deposit", "Stripe", "Succeeded", 500_000, "TXN-SCN-0003", "GW-SCN-0003", "00"),
            new PaymentSeed("BKSCN00004", "Deposit", "Transfer", "Succeeded", 850_000, "TXN-SCN-0004", "GW-SCN-0004", "00"),
            new PaymentSeed("BKSCN00005", "Payment", "Cash", "Succeeded", 5_120_000, "TXN-SCN-0005", null, "00"),
            new PaymentSeed("BKSCN00006", "Deposit", "Card", "Succeeded", 1_000_000, "TXN-SCN-0006", "GW-SCN-0006", "00"),
            new PaymentSeed("BKSCN00007", "Payment", "VNPay", "Succeeded", 4_250_000, "TXN-SCN-0007", "GW-SCN-0007", "00"),
            new PaymentSeed("BKSCN00008", "Payment", "Cash", "Succeeded", 4_250_000, "TXN-SCN-0008", null, "00"),
            new PaymentSeed("BKSCN00009", "Deposit", "Stripe", "Succeeded", 500_000, "TXN-SCN-0009", "GW-SCN-0009", "00"),
            new PaymentSeed("BKSCN00009", "Refund", "Stripe", "Succeeded", 500_000, "TXN-SCN-0009-R", "GW-SCN-0009-R", "00"),
            new PaymentSeed("BKSCN00011", "Deposit", "Cash", "Succeeded", 500_000, "TXN-SCN-0011", null, "00"),
            new PaymentSeed("BKSCN00012", "Payment", "Stripe", "Failed", 3_000_000, "TXN-SCN-0012", "GW-SCN-0012", "05"),
            new PaymentSeed("BKSCN00013", "Deposit", "Momo", "Pending", 500_000, "TXN-SCN-0013", null, null)
        };

        foreach (var item in payments)
        {
            if (await db.Payments.AnyAsync(payment => payment.TxnRef == item.Reference)) continue;
            var succeeded = item.Status == "Succeeded";
            db.Payments.Add(new Payment
            {
                Booking = bookings[item.BookingCode], Type = item.Type, Method = item.Method,
                Status = item.Status, Amount = item.Amount, TxnRef = item.Reference,
                GatewayRef = item.GatewayReference, ResponseCode = item.ResponseCode,
                CreatedAt = now.AddDays(-2), PaidAt = succeeded ? now.AddDays(-2) : null
            });
        }
        await db.SaveChangesAsync();
    }

    private static async Task SeedServicesAsync(AppDbContext db, IReadOnlyDictionary<string, Booking> bookings,
        IReadOnlyDictionary<string, Service> catalog, DateTime now)
    {
        var usages = new[]
        {
            new ServiceSeed("BKSCN00005", "Breakfast", 2, false),
            new ServiceSeed("BKSCN00005", "Minibar", 1, false),
            new ServiceSeed("BKSCN00005", "Room service", 2, false),
            new ServiceSeed("BKSCN00005", "Laundry", 1, true),
            new ServiceSeed("BKSCN00006", "Extra bed", 1, false),
            new ServiceSeed("BKSCN00006", "Parking", 2, false),
            new ServiceSeed("BKSCN00006", "Airport transfer", 1, false),
            new ServiceSeed("BKSCN00006", "Spa", 1, false),
            new ServiceSeed("BKSCN00006", "Tour booking", 1, false),
            new ServiceSeed("BKSCN00007", "Breakfast", 4, false),
            new ServiceSeed("BKSCN00007", "Late checkout", 1, false)
        };
        foreach (var item in usages)
        {
            var booking = bookings[item.BookingCode];
            var service = catalog[item.ServiceName];
            if (await db.ServiceUsages.AnyAsync(usage => usage.BookingId == booking.Id && usage.ServiceId == service.ServiceId)) continue;
            db.ServiceUsages.Add(new ServiceUsage
            {
                Booking = booking, Service = service, Quantity = item.Quantity,
                UnitPrice = service.UnitPrice, IsVoided = item.IsVoided, UsedAt = now.AddDays(-1)
            });
        }
        await db.SaveChangesAsync();
    }

    private static async Task SeedInvoicesAsync(AppDbContext db, IReadOnlyDictionary<string, Booking> bookings, DateTime now)
    {
        foreach (var (code, status) in new[]
        {
            ("BKSCN00005", InvoiceStatus.Paid),
            ("BKSCN00006", InvoiceStatus.Issued),
            ("BKSCN00007", InvoiceStatus.Paid),
            ("BKSCN00008", InvoiceStatus.Paid)
        })
        {
            var booking = bookings[code];
            if (await db.Invoices.AnyAsync(invoice => invoice.BookingId == booking.Id)) continue;
            var serviceAmount = await db.ServiceUsages
                .Where(usage => usage.BookingId == booking.Id && !usage.IsVoided)
                .SumAsync(usage => (decimal?)(usage.Quantity * usage.UnitPrice)) ?? 0;
            db.Invoices.Add(new Invoice
            {
                Booking = booking, RoomAmount = booking.TotalAmount, ServiceAmount = serviceAmount,
                TotalAmount = booking.TotalAmount + serviceAmount, Status = status,
                IssuedAt = now.AddDays(-1)
            });
        }
        await db.SaveChangesAsync();
    }

    private static async Task SeedRoomOperationsAsync(AppDbContext db, IReadOnlyDictionary<string, Room> rooms,
        string? reporterId, DateTime now, DateOnly today)
    {
        if (reporterId is null) return;
        var roomStatesInitialized = await db.RoomIncidents.AnyAsync(incident => incident.RoomId == rooms["305"].Id
            && incident.Description == "Vòi nước chảy yếu");
        var incidents = new[]
        {
            (Room: "103", Description: "Máy lạnh không hoạt động", Blocks: true, Resolved: false),
            (Room: "305", Description: "Vòi nước chảy yếu", Blocks: false, Resolved: false),
            (Room: "402", Description: "Đèn đầu giường bị hỏng", Blocks: false, Resolved: true)
        };
        foreach (var item in incidents)
        {
            var room = rooms[item.Room];
            var exists = await db.RoomIncidents.AnyAsync(incident =>
                incident.RoomId == room.Id && incident.Description == item.Description);
            if (exists) continue;
            db.RoomIncidents.Add(new RoomIncident
            {
                Room = room, Description = item.Description, BlocksRoom = item.Blocks,
                ReportedByUserId = reporterId, CreatedAt = now.AddDays(-2),
                ResolvedAt = item.Resolved ? now.AddDays(-1) : null,
                Resolution = item.Resolved ? "Đã thay bóng đèn" : null
            });
        }

        // Set demo room states only on the first seed; later staff updates are preserved.
        if (!roomStatesInitialized)
        {
            rooms["105"].Status = RoomStatus.Dirty;
            rooms["105"].PreparationMarkedForDate = today;
            rooms["203"].Status = RoomStatus.Dirty;
            rooms["303"].Status = RoomStatus.Occupied;
            rooms["304"].Status = RoomStatus.Occupied;
            rooms["305"].Status = RoomStatus.Cleaning;
        }
    }

    private static async Task SeedSeasonalRatesAsync(AppDbContext db,
        IReadOnlyDictionary<string, RoomType> types, DateOnly anchorDate)
    {
        foreach (var (typeName, startOffset, endOffset, price) in new[]
        {
            ("Standard", 30, 36, 650_000m),
            ("Deluxe", 30, 36, 1_050_000m),
            ("Suite", 60, 66, 1_850_000m)
        })
        {
            var type = types[typeName];
            var start = anchorDate.AddDays(startOffset);
            var end = anchorDate.AddDays(endOffset);
            if (await db.SeasonalRates.AnyAsync(rate => rate.RoomTypeId == type.Id && rate.Start == start && rate.End == end)) continue;
            db.SeasonalRates.Add(new SeasonalRate
            {
                RoomTypeId = type.Id, Start = start, End = end, NightlyRate = price
            });
        }
    }

    private sealed record Scenario(string Code, string Guest, string Type, string? RoomNumber,
        int StartOffset, int EndOffset, int GuestCount, BookingStatus Status, string Source);
    private static DateTime HotelTimeUtc(DateOnly date, int hour) =>
        new DateTimeOffset(date.Year, date.Month, date.Day, hour, 0, 0, TimeSpan.FromHours(7)).UtcDateTime;
    private sealed record PaymentSeed(string BookingCode, string Type, string Method, string Status,
        decimal Amount, string Reference, string? GatewayReference, string? ResponseCode);
    private sealed record ServiceSeed(string BookingCode, string ServiceName, int Quantity, bool IsVoided);
}
