using System.Security.Cryptography;
using System.Text;
using ASPHotelM2631.Domain.Entities;
using ASPHotelM2631.Infrastructure.Identity;
using ASPHotelM2631.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ASPHotelM2631.Infrastructure.Persistence.Seeding;

/// <summary>Idempotent development data for exercising every application DbSet.</summary>
public static class RoomSeeder
{
    public static async Task SeedAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var provider = scope.ServiceProvider;
        var db = provider.GetRequiredService<AppDbContext>();
        var users = provider.GetRequiredService<UserManager<ApplicationUser>>();
        var now = DateTime.UtcNow;
        var today = DateOnly.FromDateTime(now.AddHours(7));

        var standard = await EnsureRoomTypeAsync(db, "Standard", "Standard room", 2, 500_000, "Wi-Fi, Air conditioning", true);
        var deluxe = await EnsureRoomTypeAsync(db, "Deluxe", "Deluxe room", 3, 850_000, "Wi-Fi, Air conditioning, Minibar", true);
        var suite = await EnsureRoomTypeAsync(db, "Suite", "Suite room", 4, 1_500_000, "Wi-Fi, Air conditioning, Minibar, Living room", true);
        await EnsureRoomTypeAsync(db, "Retired", "Inactive room type for catalog testing", 2, 100_000, "Wi-Fi", false);

        var existingRoomNumbers = (await db.Rooms.Select(room => room.RoomNumber).ToListAsync())
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        for (var floor = 1; floor <= 9; floor++)
        {
            var roomType = ((floor - 1) % 3) switch
            {
                0 => standard,
                1 => deluxe,
                _ => suite
            };

            for (var roomOnFloor = 1; roomOnFloor <= 5; roomOnFloor++)
            {
                var number = $"{floor}{roomOnFloor:00}";
                if (existingRoomNumbers.Add(number))
                    db.Rooms.Add(new Room
                    {
                        RoomNumber = number,
                        Floor = floor,
                        RoomType = roomType,
                        MaxGuests = roomType.Name switch
                        {
                            "Standard" => 2,
                            "Deluxe" => 3,
                            "Suite" => 4,
                            _ => 1
                        },
                        Status = floor == 1 && roomOnFloor == 3
                            ? RoomStatus.Maintenance
                            : RoomStatus.Available
                    });
            }
        }
        await db.SaveChangesAsync();

        var customer = await users.FindByNameAsync("khach@hotel.test");
        var receptionist = await users.FindByNameAsync("letan@hotel.test");
        var customerGuest = await EnsureGuestAsync(db, customer, "Test Customer", "0900000001", "khach@hotel.test", "DEMO-CUSTOMER");
        var walkInGuest = await EnsureGuestAsync(db, null, "Walk-in Guest", "0900000002", "walkin@example.test", "DEMO-WALKIN");
        await db.SaveChangesAsync();

        var room101 = await db.Rooms.SingleAsync(room => room.RoomNumber == "101");
        var room102 = await db.Rooms.SingleAsync(room => room.RoomNumber == "102");
        var room201 = await db.Rooms.SingleAsync(room => room.RoomNumber == "201");
        var room301 = await db.Rooms.SingleAsync(room => room.RoomNumber == "301");

        var demoBooking = await EnsureBookingAsync(db, "BKDEMO1234", customerGuest, standard, room101, today.AddDays(10), today.AddDays(13), 2, BookingStatus.Confirmed, "Online", now.AddDays(-2), null);
        var heldBooking = await EnsureBookingAsync(db, "BKDEMO2001", customerGuest, deluxe, null, today.AddDays(20), today.AddDays(22), 3, BookingStatus.Held, "Online", now, now.AddMinutes(15));
        var checkedInBooking = await EnsureBookingAsync(db, "BKDEMO3001", walkInGuest, suite, room301, today, today.AddDays(2), 2, BookingStatus.CheckedIn, "WalkIn", now.AddHours(-3), null);
        var checkedOutBooking = await EnsureBookingAsync(db, "BKDEMO4001", walkInGuest, deluxe, room201, today.AddDays(-5), today.AddDays(-2), 2, BookingStatus.CheckedOut, "Reception", now.AddDays(-6), null);
        var cancelledBooking = await EnsureBookingAsync(db, "BKDEMO5001", customerGuest, standard, room102, today.AddDays(30), today.AddDays(32), 1, BookingStatus.Cancelled, "Online", now.AddDays(-1), null);
        _ = cancelledBooking;
        await db.SaveChangesAsync();

        await ServiceSeeder.SeedAsync(db);
        var breakfast = await db.Services.SingleAsync(service => service.Name == "Breakfast");
        var laundry = await db.Services.SingleAsync(service => service.Name == "Laundry");
        var minibar = await db.Services.SingleAsync(service => service.Name == "Minibar");

        await EnsurePaymentAsync(db, checkedOutBooking, "Payment", "Cash", "Succeeded", 2_550_000, "TXN-DEMO-4001", "CASH-DEMO-4001", "00", now.AddDays(-2), now.AddDays(-2));
        await EnsurePaymentAsync(db, checkedOutBooking, "Payment", "Cash", "Succeeded", 400_000, "TXN-DEMO-4001-SERVICES", "CASH-DEMO-4001-SERVICES", "00", now.AddDays(-2), now.AddDays(-2));
        await EnsurePaymentAsync(db, demoBooking, "Deposit", "Transfer", "Succeeded", 500_000, "TXN-DEMO-1234", "BANK-DEMO-1234", "00", now.AddDays(-1), now.AddDays(-1));
        await EnsurePaymentAsync(db, heldBooking, "Payment", "Card", "Pending", heldBooking.TotalAmount, "TXN-DEMO-2001", null, null, now, null);

        await EnsureServiceUsageAsync(db, checkedOutBooking, breakfast, 2, breakfast.UnitPrice, now.AddDays(-3));
        await EnsureServiceUsageAsync(db, checkedOutBooking, laundry, 1, laundry.UnitPrice, now.AddDays(-3));
        await EnsureServiceUsageAsync(db, checkedInBooking, minibar, 2, minibar.UnitPrice, now.AddHours(-1));
        await EnsureInvoiceAsync(db, checkedOutBooking, 2_550_000, 400_000, 2_950_000, InvoiceStatus.Paid, now.AddDays(-2));
        await EnsureAuditLogAsync(db, receptionist?.Id, "Booking.Confirm", "Booking", demoBooking.Id.ToString(), "{\"status\":\"Held\"}", "{\"status\":\"Confirmed\"}", now.AddDays(-1));
        await EnsureAuditLogAsync(db, receptionist?.Id, "Booking.CheckIn", "Booking", checkedInBooking.Id.ToString(), null, "{\"status\":\"CheckedIn\"}", now.AddHours(-3));

        if (customer is not null && !await db.EmailOtps.AnyAsync(otp => otp.UserId == customer.Id))
        {
            db.EmailOtps.Add(new EmailOtp
            {
                UserId = customer.Id,
                CodeHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes("000000"))),
                CreatedAt = now.AddDays(-1), ExpiresAt = now.AddDays(-1).AddMinutes(10),
                FailedAttempts = 0, UsedAt = now.AddDays(-1).AddMinutes(2)
            });
        }

        await db.SaveChangesAsync();
    }

    private static async Task<RoomType> EnsureRoomTypeAsync(AppDbContext db, string name, string description, int maxGuests, decimal basePrice, string amenities, bool isActive)
    {
        var item = await db.RoomTypes.SingleOrDefaultAsync(x => x.Name == name);
        if (item is not null) return item;
        item = new RoomType { Name = name, Description = description, Amenities = amenities, BasePrice = basePrice, IsActive = isActive };
        db.RoomTypes.Add(item);
        return item;
    }

    private static async Task<Guest> EnsureGuestAsync(AppDbContext db, ApplicationUser? user, string name, string phone, string email, string idNumber)
    {
        var item = user is null ? await db.Guests.SingleOrDefaultAsync(x => x.IdNumber == idNumber) : await db.Guests.SingleOrDefaultAsync(x => x.UserId == user.Id);
        if (item is not null) return item;
        item = new Guest { UserId = user?.Id, FullName = name, Phone = phone, Email = email, IdNumber = idNumber };
        db.Guests.Add(item);
        return item;
    }

    private static async Task<Booking> EnsureBookingAsync(AppDbContext db, string code, Guest guest, RoomType type, Room? room, DateOnly checkIn, DateOnly checkOut, int guests, BookingStatus status, string source, DateTime createdAt, DateTime? holdExpiresAt)
    {
        var item = await db.Bookings.SingleOrDefaultAsync(x => x.Code == code);
        if (item is not null) return item;
        item = new Booking { Code = code, Guest = guest, RoomType = type, Room = room, CheckInDate = checkIn, CheckOutDate = checkOut, GuestCount = guests, NightlyRate = type.BasePrice, TotalAmount = type.BasePrice * (checkOut.DayNumber - checkIn.DayNumber), Status = status, Source = source, HoldExpiresAt = holdExpiresAt, CreatedAt = createdAt, ActualCheckIn = status is BookingStatus.CheckedIn or BookingStatus.CheckedOut ? createdAt : null, ActualCheckOut = status == BookingStatus.CheckedOut ? createdAt : null, CancelReason = status == BookingStatus.Cancelled ? "Demo cancellation" : null };
        db.Bookings.Add(item);
        return item;
    }

    private static async Task EnsurePaymentAsync(AppDbContext db, Booking booking, string type, string method, string status, decimal amount, string txnRef, string? gatewayRef, string? responseCode, DateTime createdAt, DateTime? paidAt)
    {
        if (!await db.Payments.AnyAsync(x => x.TxnRef == txnRef)) db.Payments.Add(new Payment { Booking = booking, Type = type, Method = method, Status = status, Amount = amount, TxnRef = txnRef, GatewayRef = gatewayRef, ResponseCode = responseCode, CreatedAt = createdAt, PaidAt = paidAt });
    }

    private static async Task EnsureServiceUsageAsync(AppDbContext db, Booking booking, Service service, int quantity, decimal unitPrice, DateTime usedAt)
    {
        if (!await db.ServiceUsages.AnyAsync(x => x.BookingId == booking.Id && x.ServiceId == service.ServiceId)) db.ServiceUsages.Add(new ServiceUsage { Booking = booking, Service = service, Quantity = quantity, UnitPrice = unitPrice, UsedAt = usedAt });
    }

    private static async Task EnsureInvoiceAsync(AppDbContext db, Booking booking, decimal roomAmount, decimal serviceAmount, decimal totalAmount, InvoiceStatus status, DateTime issuedAt)
    {
        if (!await db.Invoices.AnyAsync(x => x.BookingId == booking.Id)) db.Invoices.Add(new Invoice { Booking = booking, RoomAmount = roomAmount, ServiceAmount = serviceAmount, TotalAmount = totalAmount, Status = status, IssuedAt = issuedAt });
    }

    private static async Task EnsureAuditLogAsync(AppDbContext db, string? userId, string action, string entityName, string entityId, string? oldValues, string? newValues, DateTime createdAt)
    {
        if (!await db.AuditLogs.AnyAsync(x => x.Action == action && x.EntityName == entityName && x.EntityId == entityId)) db.AuditLogs.Add(new AuditLog { UserId = userId, Action = action, EntityName = entityName, EntityId = entityId, OldValues = oldValues, NewValues = newValues, CreatedAt = createdAt });
    }
}
