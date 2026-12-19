using System.Net;
using ASPHotelM2631.Domain.Constants;
using ASPHotelM2631.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace ASPHotelM2631.Tests.Api;

[Trait("Category", "SqlApi")]
public sealed class RoomServiceSqlTests(BranchApiFixture api) : IClassFixture<BranchApiFixture>
{
    [TcFact("TC-SQL-FR6-001", "Ghi dịch vụ đồng thời với check-out", Req = "F62,F63,F53",
        Expected = "Checkout và ghi dịch vụ đọc cùng trạng thái. Hóa đơn cuối cùng có đúng tổng tiền.")]
    public async Task RecordingAndCheckoutCannotProduceAStaleInvoice()
    {
        const string code = "BKFR6RACE";
        const decimal roomAmount = 500_000m;
        const decimal serviceAmount = 50_000m;
        var service = new Service { Name = "Giặt là FR6", UnitPrice = serviceAmount };
        await using var db = api.OpenDatabase();
        var room = await db.Rooms.SingleAsync(item => item.Id == api.Room101);
        room.Status = RoomStatus.Occupied;
        var booking = new Booking
        {
            Code = code,
            Guest = new Guest { FullName = "Khách FR6", Phone = "0901234567" },
            Room = room,
            RoomTypeId = room.RoomTypeId,
            CheckInDate = BranchApiFixture.Date(0),
            CheckOutDate = BranchApiFixture.Date(1),
            GuestCount = 1,
            TotalAmount = roomAmount,
            Status = BookingStatus.CheckedIn
        };
        db.Bookings.Add(booking);
        db.Services.Add(service);
        await db.SaveChangesAsync();

        var staff = await api.Token(RoleNames.Receptionist);
        var checkoutUrl = $"/api/staff/bookings/{code}/check-out";
        var responses = await Task.WhenAll(
            api.Send(HttpMethod.Post, $"/api/reception/bookings/{code}/services", staff,
                new { serviceId = service.ServiceId, quantity = 1 }),
            api.Send(HttpMethod.Post, checkoutUrl, staff, new { collectedAmount = roomAmount, method = "Cash" }));
        using var recorded = responses[0];
        using var checkout = responses[1];

        var recordedFirst = recorded.StatusCode == HttpStatusCode.Created;
        if (recordedFirst)
        {
            Assert.Equal(HttpStatusCode.Conflict, checkout.StatusCode);
            await api.Expect(HttpStatusCode.OK, HttpMethod.Post, checkoutUrl, staff,
                new { collectedAmount = roomAmount + serviceAmount, method = "Cash" });
        }
        else
        {
            Assert.Equal(HttpStatusCode.Conflict, recorded.StatusCode);
            Assert.Equal(HttpStatusCode.OK, checkout.StatusCode);
        }

        var invoice = await db.Invoices.AsNoTracking().SingleAsync(item => item.BookingId == booking.Id);
        var lines = await db.ServiceUsages.AsNoTracking().Where(usage => usage.BookingId == booking.Id).ToListAsync();
        if (recordedFirst)
            Assert.Equal(room.Id, Assert.Single(lines).RoomId);
        else
            Assert.Empty(lines);
        Assert.Equal(recordedFirst ? serviceAmount : 0m, invoice.ServiceAmount);
        Assert.Equal(invoice.RoomAmount + invoice.ServiceAmount, invoice.TotalAmount);
        Assert.Equal(InvoiceStatus.Paid, invoice.Status);
    }
}
