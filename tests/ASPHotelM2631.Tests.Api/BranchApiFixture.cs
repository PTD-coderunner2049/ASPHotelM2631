using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using ASPHotelM2631.Application.Payments;
using ASPHotelM2631.Domain.Constants;
using ASPHotelM2631.Domain.Entities;
using ASPHotelM2631.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace ASPHotelM2631.Tests.Api;

public sealed class BranchApiFixture : IAsyncLifetime
{
    private readonly string _connectionString = NewDatabaseConnectionString();

    private HotelApiFactory? _factory;
    private HttpClient? _client;
    internal StripeStub Stripe { get; } = new();
    internal int Standard { get; private set; }
    internal int Suite { get; private set; }
    internal int Retired { get; private set; }
    internal int Room101 { get; private set; }
    internal int Room103 { get; private set; }

    internal static string NewDatabaseConnectionString() => new SqlConnectionStringBuilder(
        Environment.GetEnvironmentVariable("HOTEL_TEST_SQL")
        ?? @"Server=(localdb)\MSSQLLocalDB;Integrated Security=True;TrustServerCertificate=True")
    {
        InitialCatalog = $"ASPHotelApiTest_{Guid.NewGuid():N}",
        AttachDBFilename = ""
    }.ConnectionString;

    public async Task InitializeAsync()
    {
        _factory = new() { SqlConnectionString = _connectionString, PaymentGateway = Stripe };
        _client = _factory.Https();
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var standard = new RoomType { Name = "Standard", BasePrice = 500_000, Amenities = "Wi-Fi, điều hòa" };
        var deluxe = new RoomType { Name = "Deluxe", BasePrice = 850_000 };
        var suite = new RoomType { Name = "Suite", BasePrice = 1_500_000 };
        var retired = new RoomType { Name = "Retired", BasePrice = 100000, IsActive = false };
        db.RoomTypes.AddRange(standard, deluxe, suite, retired);
        var room101 = new Room { RoomNumber = "101", Floor = 1, RoomType = standard, MaxGuests = 2 };
        var room103 = new Room { RoomNumber = "103", Floor = 1, RoomType = standard, MaxGuests = 2, Status = RoomStatus.Maintenance };
        db.Rooms.AddRange(room101, room103,
            new Room { RoomNumber = "102", Floor = 1, RoomType = standard, MaxGuests = 2 },
            new Room { RoomNumber = "201", Floor = 2, RoomType = deluxe, MaxGuests = 3 },
            new Room { RoomNumber = "202", Floor = 2, RoomType = deluxe, MaxGuests = 3 },
            new Room { RoomNumber = "301", Floor = 3, RoomType = suite, MaxGuests = 4 });
        db.Bookings.Add(new Booking
        {
            Code = "BKDEMO1234",
            Guest = new Guest { FullName = "Khách mẫu" },
            Room = room101,
            RoomType = standard,
            CheckInDate = Date(10),
            CheckOutDate = Date(13),
            GuestCount = 2,
            NightlyRate = 500_000,
            TotalAmount = 1_500_000,
            Status = BookingStatus.Confirmed
        });
        await db.SaveChangesAsync();
        Retired = retired.Id;
        Standard = standard.Id;
        Suite = suite.Id;
        Room101 = room101.Id;
        Room103 = room103.Id;
    }

    public async Task DisposeAsync()
    {
        _client?.Dispose();
        if (_factory is not null) await _factory.DisposeAsync();
        await using var db = OpenDatabase();
        await db.Database.EnsureDeletedAsync();
    }

    internal AppDbContext OpenDatabase(params IInterceptor[] interceptors) =>
        OpenDatabase(_connectionString, interceptors);

    internal static AppDbContext OpenDatabase(string connectionString, params IInterceptor[] interceptors) =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(connectionString).AddInterceptors(interceptors).Options);

    internal Task<string> Token(string role = RoleNames.Customer) => _factory!.TokenForRole(_client!, role);

    internal Task<HttpResponseMessage> Send(HttpMethod method, string path, string? token = null, object? body = null)
    {
        var request = new HttpRequestMessage(method, path);
        if (token is not null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (body is not null) request.Content = JsonContent.Create(body);
        return SendAndDispose(request);
    }

    private async Task<HttpResponseMessage> SendAndDispose(HttpRequestMessage request)
    {
        using (request) return await _client!.SendAsync(request);
    }

    internal async Task<JsonElement> Get(string path, string? token = null)
    {
        using var response = await Send(HttpMethod.Get, path, token);
        if (response.StatusCode != HttpStatusCode.OK)
        {
            var body = await response.Content.ReadAsStringAsync();
            Assert.Fail($"GET {path} returned {(int)response.StatusCode} ({response.StatusCode}). {body}");
        }
        return await response.Json();
    }

    internal async Task Expect(HttpStatusCode status, HttpMethod method, string path,
        string? token = null, object? body = null, string? message = null)
    {
        using var response = await Send(method, path, token, body);
        Assert.Equal(status, response.StatusCode);
        if (message is not null)
            Assert.Equal(message, (await response.Json()).GetProperty("message").GetString());
    }

    internal static DateOnly Date(int days) => DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7)).AddDays(days);

    internal static object Stay(int roomTypeId, int days, int guests = 2) =>
        new { roomTypeId, checkIn = Date(days), checkOut = Date(days + 2), guests };

    internal async Task<string> CreateHold(string token, int days, int? roomType = null)
    {
        using var response = await Send(HttpMethod.Post, "/api/bookings", token, Stay(roomType ?? Standard, days));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Json()).GetProperty("code").GetString()!;
    }
}

internal sealed class StripeStub : IPaymentGateway
{
    private readonly ConcurrentDictionary<string, GatewayResult> _sessions = new();
    internal bool FailNextCheckout { get; set; }

    public Task<CheckoutInfo> CreateCheckoutAsync(string txnRef, decimal amountVnd, string description, DateTime nowUtc)
    {
        if (FailNextCheckout)
        {
            FailNextCheckout = false;
            throw new HttpRequestException("Stripe Checkout unavailable (test).");
        }

        _sessions[txnRef] = new GatewayResult(txnRef, amountVnd, true, "paid", $"pi_{Guid.NewGuid():N}");
        return Task.FromResult(new CheckoutInfo($"https://checkout.example.test/{txnRef}", nowUtc.AddMinutes(30)));
    }

    public Task<GatewayResult?> GetResultAsync(string sessionId) => Task.FromResult(_sessions.GetValueOrDefault(sessionId));

    internal void SetResult(string sessionId, bool success, decimal amount) =>
        _sessions[sessionId] = _sessions[sessionId] with
        {
            Success = success, AmountVnd = amount, ResponseCode = success ? "paid" : "unpaid"
        };
}
