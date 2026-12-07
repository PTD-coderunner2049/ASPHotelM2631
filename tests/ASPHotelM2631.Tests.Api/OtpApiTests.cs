using System.Net;
using System.Net.Http.Json;
using Xunit;

namespace ASPHotelM2631.Tests.Api;

public sealed class OtpApiTests
{
    [TcFact("TC-API-OTP-001", "Gửi lại OTP ngay bị giới hạn, xác minh bằng mã hợp lệ",
        Pre = "Đăng ký bằng email mới, OTP được thu bởi bộ gửi giả lập", Steps = "POST /api/email-verifications[/confirm] | Gửi lại ngay; xác minh bằng mã sai rồi mã đúng; gửi lại sau khi xác minh; đăng nhập.",
        Expected = "429, 400, 200, 202; đăng nhập 201 với Bearer token.")]
    public async Task ResendAndConfirm()
    {
        using var factory = new HotelApiFactory();
        using var client = factory.Https();
        const string otpPath = "/api/email-verifications";
        var identifier = ApiHelpers.NewEmail();
        using var registered = await client.Register("Tester", identifier, ApiHelpers.Password);
        Assert.Equal(HttpStatusCode.Created, registered.StatusCode);
        Assert.True(CapturingEmailSender.TryTakeCode(identifier, out var code));

        using var throttled = await client.PostAsJsonAsync(otpPath, new { identifier });
        Assert.Equal(HttpStatusCode.TooManyRequests, throttled.StatusCode);
        Assert.False(CapturingEmailSender.TryTakeCode(identifier, out _));

        var wrongCode = code == "000000" ? "000001" : "000000";
        using var rejected = await client.PostAsJsonAsync($"{otpPath}/confirm", new { identifier, code = wrongCode });
        Assert.Equal(HttpStatusCode.BadRequest, rejected.StatusCode);

        using var confirmed = await client.PostAsJsonAsync($"{otpPath}/confirm", new { identifier, code });
        Assert.Equal(HttpStatusCode.OK, confirmed.StatusCode);
        using var accepted = await client.PostAsJsonAsync(otpPath, new { identifier });
        Assert.Equal(HttpStatusCode.Accepted, accepted.StatusCode);
        Assert.False(CapturingEmailSender.TryTakeCode(identifier, out _));

        using var login = await client.Login(identifier, ApiHelpers.Password);
        Assert.Equal(HttpStatusCode.Created, login.StatusCode);
        var session = await login.Json();
        Assert.Equal("Bearer", session.GetProperty("tokenType").GetString());
        Assert.Equal(3, session.GetProperty("token").GetString()!.Split('.').Length);
    }
}
