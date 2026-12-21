using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using ASPHotelM2631.Application.RoomServices;
using ASPHotelM2631.Domain.Constants;
using ASPHotelM2631.Domain.Entities;
using ASPHotelM2631.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace ASPHotelM2631.Tests.Api;

public sealed class RoomServiceTests : IDisposable
{
    private const string Catalog = "/api/reception/service-catalog";
    private const string History = "/api/reception/service-history";
    private const string BookingCode = "BKFR6DEMO";
    private const string Lines = "/api/reception/bookings/" + BookingCode + "/services";
    private readonly HotelApiFactory _factory = new();
    private readonly HttpClient _client;
    private readonly int _roomId;
    private readonly int _otherRoomId;
    private readonly int _guestId;
    private readonly int _serviceId;
    private readonly int _bookingId;

    public RoomServiceTests()
    {
        _client = _factory.Https();
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var date = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));
        var roomType = new RoomType { Name = "Standard", BasePrice = 500_000 };
        var room = new Room { RoomNumber = "101", Floor = 1, RoomType = roomType, MaxGuests = 2, Status = RoomStatus.Occupied };
        var other = new Room { RoomNumber = "102", Floor = 1, RoomType = roomType, MaxGuests = 2 };
        var guest = new Guest { FullName = "Khách FR6", Phone = "0901234567" };
        var booking = new Booking
        {
            Code = BookingCode, Guest = guest, Room = room, RoomType = roomType, CheckInDate = date,
            CheckOutDate = date.AddDays(1), GuestCount = 1, TotalAmount = 500_000, Status = BookingStatus.CheckedIn
        };
        var service = new Service { Name = "Giặt là", UnitPrice = 50_000 };
        db.Bookings.Add(booking);
        db.Rooms.Add(other);
        db.Services.AddRange(service, new Service { Name = "Dịch vụ cũ", IsActive = false, UnitPrice = 25_000 });
        db.SaveChanges();
        (_roomId, _otherRoomId, _guestId, _serviceId, _bookingId) =
            (room.Id, other.Id, guest.GuestId, service.ServiceId, booking.Id);
    }

    [TcFact("TC-API-FR6-001", "Danh mục dịch vụ phân quyền lễ tân", Req = "FR6",
        Expected = "Không đăng nhập nhận 401, khách nhận 403 và lễ tân thấy dịch vụ đang hoạt động.")]
    public async Task CatalogChecksRoleAndFiltersInactiveServices()
    {
        using var anonymous = await _client.GetAsync(Catalog);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        await AuthorizeAsync(RoleNames.Customer);
        using var customer = await _client.GetAsync(Catalog);
        Assert.Equal(HttpStatusCode.Forbidden, customer.StatusCode);
        await AuthorizeAsync();
        var catalog = await _client.GetFromJsonAsync<ServiceCatalogItem[]>(Catalog);
        Assert.Equal(_serviceId, Assert.Single(catalog!).ServiceId);
    }

    [TcFact("TC-API-FR6-002", "Ghi và hủy dịch vụ với giá tại thời điểm sử dụng", Req = "F61,F62,F63",
        Expected = "Sửa số lượng giữ đơn giá cũ. Dòng hủy còn trong lịch sử và được bỏ khỏi tổng tiền.")]
    public async Task RecordsChangesAndVoidsWithoutRepricing()
    {
        await AuthorizeAsync();
        var line = await RecordAsync();
        Assert.Equal(_roomId, line.RoomId);
        Assert.Equal(50_000m, line.UnitPrice);
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var service = await db.Services.SingleAsync(item => item.ServiceId == _serviceId);
            service.UnitPrice = 80_000m;
            await db.SaveChangesAsync();
        }
        var url = Lines + "/" + line.ServiceUsageId;
        using var edited = await _client.PutAsJsonAsync(url, new UpdateServiceRequest(3));
        var updated = await ReadAsync<ServiceLine>(edited, HttpStatusCode.OK);
        Assert.Equal(50_000m, updated.UnitPrice);
        Assert.Equal(150_000m, updated.Amount);
        Assert.Equal(650_000m, (await BillAsync()).TotalAmount);
        using var voided = await _client.DeleteAsync(url);
        Assert.True((await ReadAsync<ServiceLine>(voided, HttpStatusCode.OK)).IsVoided);
        var bill = await BillAsync();
        Assert.Equal(500_000m, bill.TotalAmount);
        Assert.True(Assert.Single(bill.Lines).IsVoided);
        using var retry = await _client.DeleteAsync(url);
        Assert.True((await ReadAsync<ServiceLine>(retry, HttpStatusCode.OK)).IsVoided);
        using var invalidEdit = await _client.PutAsJsonAsync(url, new UpdateServiceRequest(4));
        Assert.Equal(HttpStatusCode.Conflict, invalidEdit.StatusCode);
    }

    [TcFact("TC-API-FR6-003", "Chặn ghi dịch vụ khi chưa check-in hoặc đã lập hóa đơn", Req = "F62,F63",
        Expected = "API trả 409 cho booking chưa check-in hoặc đã lập hóa đơn và giữ nguyên dòng cũ.")]
    public async Task LocksServiceEditsOutsideTheUnbilledStay()
    {
        await AuthorizeAsync();
        var line = await RecordAsync();
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var booking = await db.Bookings.SingleAsync(item => item.Id == _bookingId);
        booking.Status = BookingStatus.Confirmed;
        await db.SaveChangesAsync();
        using var beforeCheckIn = await _client.PostAsJsonAsync(Lines, new RecordServiceRequest(_serviceId, 1));
        Assert.Equal(HttpStatusCode.Conflict, beforeCheckIn.StatusCode);

        booking.Status = BookingStatus.CheckedIn;
        db.Invoices.Add(new Invoice
        {
            BookingId = _bookingId, RoomAmount = 500_000m, ServiceAmount = 50_000m, TotalAmount = 550_000m
        });
        await db.SaveChangesAsync();
        using var afterInvoice = await _client.PostAsJsonAsync(Lines, new RecordServiceRequest(_serviceId, 1));
        using var editAfterInvoice = await _client.PutAsJsonAsync(Lines + "/" + line.ServiceUsageId, new UpdateServiceRequest(2));
        using var cancelAfterInvoice = await _client.DeleteAsync(Lines + "/" + line.ServiceUsageId);
        Assert.Equal(HttpStatusCode.Conflict, afterInvoice.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, editAfterInvoice.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, cancelAfterInvoice.StatusCode);
        Assert.False(Assert.Single((await BillAsync()).Lines).IsVoided);
    }

    [TcFact("TC-API-FR6-004", "Tra lịch sử theo phòng sử dụng và khách khi booking chuyển phòng", Req = "F61,F64",
        Expected = "Lịch sử giữ phòng của từng lượt sử dụng và hỗ trợ kết hợp bộ lọc, phân trang.")]
    public async Task HistoryKeepsTheOriginalRoomAfterMovingTheBooking()
    {
        await AuthorizeAsync();
        var oldLine = await RecordAsync();
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var booking = await db.Bookings.SingleAsync(item => item.Id == _bookingId);
            booking.RoomId = _otherRoomId;
            await db.SaveChangesAsync();
        }
        var newLine = await RecordAsync();
        Assert.Equal(_otherRoomId, newLine.RoomId);

        var original = await _client.GetFromJsonAsync<ServiceHistoryPage>($"{History}?roomId={_roomId}&guestId={_guestId}");
        Assert.Equal(oldLine.ServiceUsageId, Assert.Single(original!.Items).Line.ServiceUsageId);
        var moved = await _client.GetFromJsonAsync<ServiceHistoryPage>($"{History}?roomId={_otherRoomId}");
        Assert.Equal(newLine.ServiceUsageId, Assert.Single(moved!.Items).Line.ServiceUsageId);
        var page = await _client.GetFromJsonAsync<ServiceHistoryPage>($"{History}?guestId={_guestId}&pageSize=1&page=2");
        Assert.Equal(2, page!.Total);
        Assert.Equal(oldLine.ServiceUsageId, Assert.Single(page.Items).Line.ServiceUsageId);
    }

    private async Task AuthorizeAsync(string role = RoleNames.Receptionist)
    {
        _client.DefaultRequestHeaders.Authorization = null;
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", await _factory.TokenForRole(_client, role));
    }

    private async Task<ServiceLine> RecordAsync()
    {
        using var response = await _client.PostAsJsonAsync(Lines, new RecordServiceRequest(_serviceId, 1));
        return await ReadAsync<ServiceLine>(response, HttpStatusCode.Created);
    }

    private async Task<RoomServiceBill> BillAsync() => (await _client.GetFromJsonAsync<RoomServiceBill>(Lines))!;

    private static async Task<T> ReadAsync<T>(HttpResponseMessage response, HttpStatusCode expected)
    {
        Assert.True(response.StatusCode == expected, $"Expected {expected}, got {response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        return (await response.Content.ReadFromJsonAsync<T>())!;
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }
}
