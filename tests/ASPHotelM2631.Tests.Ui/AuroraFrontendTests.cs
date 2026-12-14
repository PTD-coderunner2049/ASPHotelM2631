using OpenQA.Selenium;
using OpenQA.Selenium.Chrome;
using OpenQA.Selenium.Support.UI;
using Xunit;

namespace ASPHotelM2631.Tests.Ui;

[Trait("Category", "UI")]
public sealed class AuroraFrontendTests : IDisposable
{
    private const string DemoPassword = "Staff@123";
    private readonly ChromeDriver _browser;
    private readonly WebDriverWait _wait;
    private readonly Uri _baseUrl = new(Environment.GetEnvironmentVariable("UI_BASE_URL") ?? "http://localhost:5160");

    public AuroraFrontendTests()
    {
        var options = new ChromeOptions { PageLoadStrategy = PageLoadStrategy.Eager };
        options.AddArgument("--window-size=1440,1000");
        if (Environment.GetEnvironmentVariable("UI_SHOW_BROWSER") != "1")
            options.AddArgument("--headless=new");
        _browser = new ChromeDriver(options);
        _browser.Manage().Timeouts().PageLoad = TimeSpan.FromSeconds(30);
        _wait = new WebDriverWait(_browser, TimeSpan.FromSeconds(10));
        _wait.IgnoreExceptionTypes(typeof(StaleElementReferenceException));
    }

    [TcFact("TC-UI-AURORA-001", "Khách tìm phòng và xem chi tiết", Steps = "Mở trang khách | Gửi form tìm phòng | Mở kết quả đầu tiên", Expected = "Chi tiết hiển thị đúng số phòng đã chọn")]
    public void CustomerCanSearchAndOpenRoom() => Run("TC-UI-AURORA-001", "", () =>
    {
        Find("#app form[data-action='search'] button").Click();
        Find("#app form[data-action='filter']");
        var room = Find("#app .roomcard .pill");
        var roomNumber = room.Text;
        Find("#app [data-click='room']").Click();
        Assert.Equal(roomNumber, Find("#app .detailphoto").GetDomAttribute("alt"));
    });

    [TcFact("TC-UI-AURORA-002", "Sai thông tin đăng nhập", Steps = "Nhập email không tồn tại và gửi form", Expected = "Có thông báo lỗi và vẫn ở form đăng nhập")]
    public void InvalidCredentialsKeepLoginForm() => Run("TC-UI-AURORA-002", "account", () =>
    {
        Login("selenium-nonexistent@hotel.test");
        Assert.Contains("mật khẩu", Find(".toast").Text, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("/aurora/pages/account.html", new Uri(_browser.Url).AbsolutePath);
        Assert.True(Find("form[data-action='login']").Displayed);
    });

    [TcFact("TC-UI-AURORA-003", "Khách đăng nhập và đăng xuất", Steps = "Đăng nhập tài khoản mẫu | Đăng xuất", Expected = "Mở trang khách rồi trở về trạng thái chưa đăng nhập")]
    public void CustomerCanLogInAndOut() => Run("TC-UI-AURORA-003", "account", () =>
    {
        Login("khach@hotel.test");
        var logout = Find("#identity [data-click='logout']");
        Assert.Equal("/aurora/pages/customer.html", new Uri(_browser.Url).AbsolutePath);
        Assert.Contains("KhachHang", Find("#identity span").Text);
        logout.Click();
        Assert.True(Find("#identity a[href='account.html#0']").Displayed);
    });

    [TcFact("TC-UI-AURORA-004", "Lễ tân xem chi tiết booking", Steps = "Đăng nhập lễ tân | Mở danh sách booking | Chọn Chi tiết", Expected = "Màn hình chi tiết hiển thị mã booking đã chọn")]
    public void ReceptionCanOpenBookingDetails() => Run("TC-UI-AURORA-004", "account", () =>
    {
        Login("letan@hotel.test");
        OpenStaffTab(2);
        var booking = Find("#app [data-click='staffBooking']");
        var code = booking.GetDomAttribute("data-id");
        booking.Click();
        Assert.Contains(code!, Find("#app .detail-table").FindElement(By.XPath("../h2")).Text);
    });

    [TcFact("TC-UI-AURORA-005", "Buồng phòng mở sơ đồ phòng", Steps = "Đăng nhập buồng phòng | Mở sơ đồ | Chọn Báo cáo sự cố", Expected = "Hiện form báo cáo sự cố của phòng đã chọn")]
    public void HousekeepingCanOpenIncidentForm() => Run("TC-UI-AURORA-005", "account", () =>
    {
        Login("buongphong@hotel.test");
        OpenStaffTab(1);
        Find("#app .roomtile [data-click='openIssueModal']").Click();
        Assert.True(Find("#app form[data-action='issue']").Displayed);
    });

    [TcFact("TC-UI-AURORA-006", "Quản trị xem danh sách nhân viên", Steps = "Đăng nhập quản trị | Mở Nhân viên", Expected = "Hiện form quản lý và tài khoản lễ tân mẫu")]
    public void AdminCanOpenStaffCatalog() => Run("TC-UI-AURORA-006", "account", () =>
    {
        Login("admin@hotel.test");
        OpenStaffTab(4);
        Assert.True(Find("#app form[data-action='crud']").Displayed);
        Assert.Contains("letan@hotel.test", Find("#app table").Text);
    });

    [TcFact("TC-UI-AURORA-007", "Kế toán mở báo cáo doanh thu", Steps = "Đăng nhập kế toán | Mở trang doanh thu", Expected = "Hiện tổng thu và bảng báo cáo trả về từ API")]
    public void AccountantCanOpenRevenueReport() => Run("TC-UI-AURORA-007", "account", () =>
    {
        Login("ketoan@hotel.test");
        Find("a[href='accounting-revenue.html']").Click();
        Assert.Contains("Tổng thu", Find("#revenue-result strong").Text);
        Assert.True(Find("#revenue-result table").Displayed);
    });

    [TcFact("TC-UI-AURORA-008", "Chặn truy cập trang nhân viên khi chưa đăng nhập", Steps = "Mở trực tiếp trang buồng phòng bằng phiên mới", Expected = "Hiện yêu cầu đăng nhập và không hiện sơ đồ phòng")]
    public void GuestCannotAccessStaffWorkspace() => Run("TC-UI-AURORA-008", "housekeeping", () =>
    {
        Assert.True(Find("#app a[href='account.html#0']").Displayed);
        Assert.Empty(_browser.FindElements(By.CssSelector("#app .roomtile")));
    });

    private void Login(string email)
    {
        const string form = "form[data-action='login']";
        Find($"{form} [name='email']").SendKeys(email);
        Find($"{form} [name='password']").SendKeys(DemoPassword);
        Find($"{form} button").Click();
    }

    private void OpenStaffTab(int page)
    {
        Find("#identity [data-click='logout']");
        Find($"[data-page='{page}']").Click();
    }

    private IWebElement Find(string selector)
    {
        try
        {
            return _wait.Until(browser => browser.FindElements(By.CssSelector(selector))
                .FirstOrDefault(element => element.Displayed))!;
        }
        catch (WebDriverTimeoutException ex)
        {
            var page = _browser.FindElement(By.TagName("body")).Text;
            throw new WebDriverTimeoutException($"Không thấy {selector} tại {_browser.Url}. Nội dung: {page}", ex);
        }
    }

    private void Run(string id, string page, Action test)
    {
        var path = page.Length == 0 ? "/" : $"/aurora/pages/{page}.html";
        try
        {
            _browser.Navigate().GoToUrl(new Uri(_baseUrl, path));
            Find(page switch
            {
                "" => "#app form[data-action='search']",
                "account" => "#app form[data-action='login']",
                _ => "#app a[href='account.html#0']",
            });
            Capture(id, "01-start.png");
            test();
        }
        finally
        {
            Capture(id, "02-end.png");
        }
    }

    private void Capture(string id, string fileName)
    {
        var evidence = Environment.GetEnvironmentVariable("EVIDENCE_DIR");
        if (string.IsNullOrWhiteSpace(evidence)) return;
        var directory = Directory.CreateDirectory(Path.Combine(evidence, id));
        _browser.GetScreenshot().SaveAsFile(Path.Combine(directory.FullName, fileName));
    }

    public void Dispose() => _browser.Dispose();
}
