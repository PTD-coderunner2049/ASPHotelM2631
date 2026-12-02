using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using ASPHotelM2631.Domain.Entities;
using ASPHotelM2631.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace ASPHotelM2631.Tests.Api;

public abstract class Fr5ApiFixture : IAsyncLifetime
{
    private readonly string _connectionString = new SqlConnectionStringBuilder(
        Environment.GetEnvironmentVariable("HOTEL_TEST_SQL")
        ?? @"Server=(localdb)\MSSQLLocalDB;Integrated Security=True;TrustServerCertificate=True")
    {
        InitialCatalog = $"ASPHotelFr5Test_{Guid.NewGuid():N}",
        AttachDBFilename = ""
    }.ConnectionString;

    private HotelApiFactory _factory = null!;
    private HttpClient _client = null!;

    protected DateOnly Today { get; } = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));
    protected int Room101 { get; private set; }
    protected int Room102 { get; private set; }
    protected int Room103 { get; private set; }
    protected int Room104 { get; private set; }
    protected int Room105 { get; private set; }
    protected int Room106 { get; private set; }

    public async Task InitializeAsync()
    {
        _factory = new HotelApiFactory { SqlConnectionString = _connectionString };
        _client = _factory.Https();
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var standard = new RoomType { Name = "Standard", MaxGuests = 2, BasePrice = 500_000 };
        var room101 = new Room { RoomNumber = "101", Floor = 1, RoomType = standard };
        var room102 = new Room { RoomNumber = "102", Floor = 1, RoomType = standard };
        var room103 = new Room { RoomNumber = "103", Floor = 1, RoomType = standard, Status = RoomStatus.Dirty };
        var room104 = new Room { RoomNumber = "104", Floor = 1, RoomType = standard, Status = RoomStatus.Occupied };
        var room105 = new Room { RoomNumber = "105", Floor = 1, RoomType = standard, Status = RoomStatus.Maintenance };
        var room106 = new Room { RoomNumber = "106", Floor = 1, RoomType = standard, Status = RoomStatus.Dirty, IsActive = false };
        var room201 = new Room { RoomNumber = "201", Floor = 2, RoomType = standard, Status = RoomStatus.Cleaning };
        db.Rooms.AddRange(room201, room106, room105, room104, room103, room102, room101);
        db.Bookings.AddRange(
            new Booking
            {
                Code = "BKFR5ARRIVAL", Room = room101, RoomType = standard,
                Guest = new Guest { FullName = "Arrival Guest", Phone = "0900000101" },
                CheckInDate = Today, CheckOutDate = Today.AddDays(2), GuestCount = 1,
                NightlyRate = 500_000, TotalAmount = 1_000_000, Status = BookingStatus.Confirmed
            },
            new Booking
            {
                Code = "BKFR5INHOUSE", Room = room104, RoomType = standard,
                Guest = new Guest { FullName = "In-house Guest", IdNumber = "PASS104" },
                CheckInDate = Today.AddDays(-1), CheckOutDate = Today.AddDays(1), GuestCount = 1,
                NightlyRate = 500_000, TotalAmount = 1_000_000, Status = BookingStatus.CheckedIn
            });
        await db.SaveChangesAsync();
        Room101 = room101.Id;
        Room102 = room102.Id;
        Room103 = room103.Id;
        Room104 = room104.Id;
        Room105 = room105.Id;
        Room106 = room106.Id;
    }

    public async Task DisposeAsync()
    {
        _client?.Dispose();
        if (_factory is not null) await _factory.DisposeAsync();
        await using var db = new AppDbContext(
            new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(_connectionString).Options);
        await db.Database.EnsureDeletedAsync();
    }

    protected Task<string> Token(string role) => _factory.TokenForRole(_client, role);

    protected Task<JsonElement> Get(string path, string token) => Send(HttpMethod.Get, path, token);

    protected async Task<JsonElement> Send(HttpMethod method, string path, string? token = null,
        object? body = null, HttpStatusCode expected = HttpStatusCode.OK)
    {
        using var request = new HttpRequestMessage(method, path);
        if (token is not null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (body is not null) request.Content = JsonContent.Create(body);
        using var response = await _client.SendAsync(request);
        Assert.Equal(expected, response.StatusCode);
        return expected == HttpStatusCode.OK ? await response.Json() : default;
    }

    protected async Task<JsonElement> RoomOnBoard(int id, string token)
    {
        var board = await Get("/api/staff/rooms/board", token);
        return Assert.Single(board.EnumerateArray(), room => room.GetProperty("roomId").GetInt32() == id);
    }
}
