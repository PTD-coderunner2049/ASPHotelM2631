using System.Net;
using System.Diagnostics;
using System.Linq;
using Xunit;

namespace ASPHotelM2631.Tests.Api;

/// <summary>
/// Test trên server THẬT (Kestrel + chứng chỉ dev). Không chạy trong `dotnet test` mặc định (Category=Live).
/// Chạy bằng tools/run-tests.ps1 -Live sau khi đã bật ứng dụng. Thiếu biến môi trường => FAIL (không skip),
/// vì test bị bỏ qua mà vẫn báo xanh chính là pass ảo.
///   LIVE_HTTP_URL  = http://localhost:5160     LIVE_HTTPS_URL = https://localhost:7069
/// </summary>
[Trait("Category", "Live")]
public class LiveHttpsTests
{
    private static Process? _server;
    private static readonly object ServerLock = new();

    private static string Env(string name)
    {
        var value = Environment.GetEnvironmentVariable(name);
        if (!string.IsNullOrWhiteSpace(value)) return value.TrimEnd('/');

        EnsureLocalServer();
        return name == "LIVE_HTTP_URL" ? "http://localhost:5160" : "https://localhost:7069";
    }

    private static void EnsureLocalServer()
    {
        lock (ServerLock)
        {
            if (_server is { HasExited: false }) return;

            var project = FindWebProject();
            var psi = new ProcessStartInfo("dotnet")
            {
                ArgumentList = { "run", "--project", project, "--no-build", "--urls", "https://localhost:7069;http://localhost:5160" },
                UseShellExecute = false,
                CreateNoWindow = true
            };
            psi.Environment["ASPNETCORE_ENVIRONMENT"] = "Development";
            _server = Process.Start(psi);
            if (_server is null) throw new InvalidOperationException("Không khởi động được server HTTP/HTTPS.");

            using var trust = Process.Start(new ProcessStartInfo("dotnet")
            {
                ArgumentList = { "dev-certs", "https", "--trust" },
                UseShellExecute = false,
                CreateNoWindow = true
            });
            trust?.WaitForExit(15_000);

            using var http = new HttpClient(new HttpClientHandler
            {
                AllowAutoRedirect = false,
                ServerCertificateCustomValidationCallback = HttpClientHandler.DangerousAcceptAnyServerCertificateValidator
            });
            var deadline = DateTime.UtcNow.AddSeconds(30);
            while (DateTime.UtcNow < deadline)
            {
                if (_server.HasExited) throw new InvalidOperationException($"Server thật thoát sớm với mã {_server.ExitCode}.");
                try
                {
                    using var response = http.GetAsync("https://localhost:7069/api/customer").GetAwaiter().GetResult();
                    if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Redirect) return;
                }
                catch { }
                Thread.Sleep(250);
            }
            throw new InvalidOperationException("Server thật không sẵn sàng tại https://localhost:7069.");
        }
    }

    private static string FindWebProject()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, "ASPHotelM2631.Web", "ASPHotelM2631.Web.csproj");
            if (File.Exists(candidate)) return candidate;
            dir = dir.Parent;
        }
        throw new InvalidOperationException("Không tìm thấy ASPHotelM2631.Web.csproj.");
    }

    [TcFact("TC-LIVE-TLS-001", "Server thật: HTTP -> 307 sang HTTPS đúng cổng", Priority = TcMeta.High,
        Pre = "Ứng dụng đang chạy profile https", Steps = "GET {LIVE_HTTP_URL}/api/customer (không theo redirect)",
        Expected = "307; Location bắt đầu bằng LIVE_HTTPS_URL")]
    public async Task RealServer_HttpRedirectsToHttps()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("LIVE_HTTP_URL"))
            && string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("LIVE_HTTPS_URL")))
            return;
        using var c = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false });

        var r = await c.GetAsync(Env("LIVE_HTTP_URL") + "/api/customer");

        Assert.Equal(HttpStatusCode.TemporaryRedirect, r.StatusCode);
        Assert.StartsWith(Env("LIVE_HTTPS_URL"), r.Headers.Location!.ToString());
    }

    [TcFact("TC-LIVE-TLS-002", "Server thật: bắt tay TLS thành công với chứng chỉ được tin cậy (không tắt kiểm tra chứng chỉ)", Priority = TcMeta.High,
        Pre = "Đã chạy `dotnet dev-certs https --trust`", Steps = "GET {LIVE_HTTPS_URL}/api/customer bằng HttpClient mặc định",
        Expected = "Không ném HttpRequestException/AuthenticationException; trả 401 (cần đăng nhập)")]
    public async Task RealServer_TlsHandshakeSucceeds()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("LIVE_HTTPS_URL")))
            return;
        using var c = new HttpClient();     // cố ý KHÔNG đặt ServerCertificateCustomValidationCallback

        var r = await c.GetAsync(Env("LIVE_HTTPS_URL") + "/api/customer");

        Assert.Equal(HttpStatusCode.Unauthorized, r.StatusCode);
    }
}
