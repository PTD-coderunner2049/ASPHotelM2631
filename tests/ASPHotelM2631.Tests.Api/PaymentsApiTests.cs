using System.Net;
using System.Text.Json;
using ASPHotelM2631.Domain.Constants;
using Xunit;

namespace ASPHotelM2631.Tests.Api;

[Trait("Category", "SqlApi")]
public sealed class PaymentsApiTests(BranchApiFixture api) : IClassFixture<BranchApiFixture>
{
    private const string ReturnPath = "/api/payments/stripe/return";

    [TcFact("TC-SQL-PAY-001", "Tạo Checkout và xem bản ghi chờ thanh toán",
        Pre = "Khách có booking Held giá 1000000; Stripe giả lập", Steps = "GET/POST /api/bookings/{code}/payments | Đọc danh sách ban đầu; khởi tạo Checkout; đọc danh sách lại.",
        Expected = "200 với danh sách rỗng; 200 có URL Checkout, mã và hạn; danh sách có Card/Pending, đúng mã, số tiền 1000000, paidAt=null.")]
    public async Task StartAndList()
    {
        var token = await api.Token();
        var code = await api.CreateHold(token, 45);
        Assert.Empty((await api.Get(Payments(code), token)).EnumerateArray());

        var session = await Start(token, code);
        var payment = await GetPayment(token, code);
        Assert.Equal(session, payment.GetProperty("txnRef").GetString());
        Assert.Equal("Card", payment.GetProperty("method").GetString());
        Assert.Equal("Pending", payment.GetProperty("status").GetString());
        Assert.Equal(1_000_000m, payment.GetProperty("amount").GetDecimal());
        Assert.Equal(JsonValueKind.Null, payment.GetProperty("paidAt").ValueKind);
    }

    [TcFact("TC-SQL-PAY-002", "Chặn truy cập thanh toán của khách khác, nhân viên và khách ẩn danh",
        Pre = "A có booking Held; có token B và lễ tân", Steps = "GET/POST /api/bookings/{code}/payments | B gọi GET/POST trên booking A; thử GET/POST không token và với lễ tân; A đọc lại danh sách.",
        Expected = "B nhận 404; không token 401; lễ tân 403; A đọc danh sách 200 và rỗng.")]
    public async Task PaymentAccess()
    {
        var owner = await api.Token();
        var other = await api.Token();
        var staff = await api.Token(RoleNames.Receptionist);
        var code = await api.CreateHold(owner, 50);
        var path = Payments(code);

        foreach (var method in new[] { HttpMethod.Get, HttpMethod.Post })
        {
            await api.Expect(HttpStatusCode.NotFound, method, path, other);
            await api.Expect(HttpStatusCode.Unauthorized, method, path);
            await api.Expect(HttpStatusCode.Forbidden, method, path, staff);
        }
        Assert.Empty((await api.Get(path, owner)).EnumerateArray());
    }

    [TcFact("TC-SQL-PAY-003", "Từ chối tạo Checkout cho booking đã hủy",
        Pre = "Khách đã hủy booking", Steps = "POST /api/bookings/{code}/payments | Khởi tạo thanh toán rồi đọc danh sách thanh toán.",
        Expected = "409; danh sách vẫn rỗng.")]
    public async Task CancelledBookingNotPayable()
    {
        var token = await api.Token();
        var code = await api.CreateHold(token, 55);
        await api.Expect(HttpStatusCode.NoContent, HttpMethod.Delete, Booking(code), token);

        await api.Expect(HttpStatusCode.Conflict, HttpMethod.Post, Payments(code), token,
            message: "Đặt phòng không ở trạng thái chờ thanh toán hoặc sắp hết hạn giữ chỗ.");
        Assert.Empty((await api.Get(Payments(code), token)).EnumerateArray());
    }

    [TcFact("TC-SQL-PAY-004", "Thanh toán thành công và xử lý callback lặp",
        Pre = "Checkout đang Pending; cổng trả về giao dịch thành công đủ tiền", Steps = "GET /api/payments/stripe/return | Gọi return hai lần với cùng session; đọc booking và danh sách thanh toán.",
        Expected = "Hai lần 200, Succeeded/Confirmed; booking Confirmed; đúng một bản ghi Succeeded có paidAt.")]
    public async Task SuccessfulReturn()
    {
        var token = await api.Token();
        var code = await api.CreateHold(token, 60);
        var session = await Start(token, code);

        var first = await api.Get($"{ReturnPath}?session_id={session}");
        AssertReturn(first, code, "Succeeded", "Confirmed");
        var paidAt = (await GetPayment(token, code)).GetProperty("paidAt").GetDateTime();

        var replay = await api.Get($"{ReturnPath}?session_id={session}");
        AssertReturn(replay, code, "Succeeded", "Confirmed");
        var payment = await GetPayment(token, code);
        Assert.Equal(paidAt, payment.GetProperty("paidAt").GetDateTime());
        Assert.Equal("Succeeded", payment.GetProperty("status").GetString());
        Assert.Equal("Confirmed", (await api.Get(Booking(code), token)).GetProperty("status").GetString());
    }

    [TcFact("TC-SQL-PAY-005", "Thanh toán thất bại giữ nguyên booking",
        Pre = "Checkout Pending; cổng trả về giao dịch thất bại", Steps = "GET /api/payments/stripe/return | Gọi return rồi đọc booking và lịch sử thanh toán.",
        Expected = "200, Failed/Held; booking Held; bản ghi Failed và paidAt=null.")]
    public async Task FailedReturn()
    {
        var token = await api.Token();
        var code = await api.CreateHold(token, 65);
        var session = await Start(token, code);
        api.Stripe.SetResult(session, success: false, amount: 1_000_000m);

        var result = await api.Get($"{ReturnPath}?session_id={session}");
        AssertReturn(result, code, "Failed", "Held");
        var payment = await GetPayment(token, code);
        Assert.Equal("Failed", payment.GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.Null, payment.GetProperty("paidAt").ValueKind);
        Assert.Equal("Held", (await api.Get(Booking(code), token)).GetProperty("status").GetString());
    }

    [TcFact("TC-SQL-PAY-006", "Từ chối session không xác nhận được hoặc sai số tiền",
        Pre = "Checkout Pending; có session không tồn tại và session sai số tiền", Steps = "GET /api/payments/stripe/return | Gọi return cho session thiếu, session lạ và session lệch 1 VND; đọc lại booking và lịch sử.",
        Expected = "Ba phản hồi 400; booking Held và thanh toán vẫn Pending.")]
    public async Task InvalidReturn()
    {
        var token = await api.Token();
        var code = await api.CreateHold(token, 70);
        var session = await Start(token, code);
        api.Stripe.SetResult(session, success: true, amount: 999_999m);

        await api.Expect(HttpStatusCode.BadRequest, HttpMethod.Get, ReturnPath);
        await api.Expect(HttpStatusCode.BadRequest, HttpMethod.Get, $"{ReturnPath}?session_id=missing",
            message: "Không xác nhận được thanh toán.");
        await api.Expect(HttpStatusCode.BadRequest, HttpMethod.Get, $"{ReturnPath}?session_id={session}",
            message: "Không xác nhận được thanh toán.");
        Assert.Equal("Pending", (await GetPayment(token, code)).GetProperty("status").GetString());
        Assert.Equal("Held", (await api.Get(Booking(code), token)).GetProperty("status").GetString());
    }

    [TcFact("TC-SQL-PAY-007", "Thông báo quay lại từ hủy Stripe Checkout",
        Pre = "Checkout Pending; không cần token cho callback", Steps = "GET /api/payments/stripe/cancel | Gọi URL cancel không token rồi xem booking và lịch sử bằng token khách.",
        Expected = "200 với thông báo hủy; booking Held; bản ghi vẫn Pending.")]
    public async Task CancelReturn()
    {
        var token = await api.Token();
        var code = await api.CreateHold(token, 75);
        await Start(token, code);

        await api.Expect(HttpStatusCode.OK, HttpMethod.Get, "/api/payments/stripe/cancel",
            message: "Bạn đã hủy thanh toán.");
        Assert.Equal("Pending", (await GetPayment(token, code)).GetProperty("status").GetString());
        Assert.Equal("Held", (await api.Get(Booking(code), token)).GetProperty("status").GetString());
    }

    [TcFact("TC-SQL-PAY-008", "Thử lại sau khi Stripe lỗi tạo Checkout",
        Pre = "Booking Held còn hạn. Stripe giả lập lỗi ở lần tạo Checkout đầu tiên.",
        Steps = "Gọi tạo Checkout khi Stripe lỗi, xác nhận booking vẫn Held, sau đó gọi lại khi Stripe đã phục hồi.",
        Expected = "Lần thử lại trả HTTP 200 và cung cấp link Checkout hợp lệ.")]
    public async Task RetryAfterCheckoutCreationFailure()
    {
        var token = await api.Token();
        var code = await api.CreateHold(token, 80);
        api.Stripe.FailNextCheckout = true;

        using var failed = await api.Send(HttpMethod.Post, Payments(code), token);
        Assert.InRange((int)failed.StatusCode, 500, 599);
        Assert.Equal("Held", (await api.Get(Booking(code), token)).GetProperty("status").GetString());

        using var retry = await api.Send(HttpMethod.Post, Payments(code), token);
        Assert.True(retry.StatusCode == HttpStatusCode.OK,
            $"Retry expected HTTP 200, actual HTTP {(int)retry.StatusCode}: {await retry.Content.ReadAsStringAsync()}");
        var link = await retry.Json();
        Assert.StartsWith("https://checkout.example.test/", link.GetProperty("paymentUrl").GetString());
    }

    private async Task<string> Start(string token, string code)
    {
        using var response = await api.Send(HttpMethod.Post, Payments(code), token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var link = await response.Json();
        var txnRef = link.GetProperty("txnRef").GetString();
        Assert.StartsWith($"{code}P", txnRef);
        Assert.Equal($"https://checkout.example.test/{txnRef}", link.GetProperty("paymentUrl").GetString());
        Assert.True(link.GetProperty("expiresAtUtc").GetDateTime() > DateTime.UtcNow);
        return txnRef!;
    }

    private async Task<JsonElement> GetPayment(string token, string code) =>
        Assert.Single((await api.Get(Payments(code), token)).EnumerateArray());

    private static void AssertReturn(JsonElement result, string code, string paymentStatus, string bookingStatus)
    {
        Assert.Equal(code, result.GetProperty("bookingCode").GetString());
        Assert.Equal(paymentStatus, result.GetProperty("paymentStatus").GetString());
        Assert.Equal(bookingStatus, result.GetProperty("bookingStatus").GetString());
    }

    private static string Booking(string code) => $"/api/bookings/{code}";
    private static string Payments(string code) => $"{Booking(code)}/payments";
}
