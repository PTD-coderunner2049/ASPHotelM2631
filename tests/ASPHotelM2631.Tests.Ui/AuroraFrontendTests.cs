using OpenQA.Selenium;
using Xunit;
using Xunit.Abstractions;

namespace ASPHotelM2631.Tests.Ui;

[Trait("Category", "UI")]
public sealed class AuroraFrontendTests(ITestOutputHelper output) : UiTestBase(output)
{
    private IWebElement Find(string selector) => Driver.FindElement(By.CssSelector(selector));
    private IWebElement Visible(string selector) => Wait.Until(d =>
        d.FindElements(By.CssSelector(selector)).FirstOrDefault(e => e.Displayed))!;
    private IWebElement Button(string label) => Wait.Until(d => d.FindElements(By.TagName("button"))
        .FirstOrDefault(e => e.Displayed && e.Text == label))!;
    private void Message(string text) => Assert.Contains(text, Visible("[data-message]").Text);

    private void Login(string account = "khach", bool valid = true)
    {
        Open(BaseUrl + "/Auth/Login", "login-form");
        Find("[name=identifier]").SendKeys(account + "@hotel.test");
        Find("[name=password]").SendKeys(valid ? "Staff@123" : "WrongPassword123");
        Find("[data-login-form] button[type=submit]").Click();
    }

    private void Dashboard()
    {
        Wait.Until(d => new Uri(d.Url).AbsolutePath.StartsWith("/Dashboard", StringComparison.OrdinalIgnoreCase));
        Step("dashboard");
    }

    private string Search(bool invalidDates = false)
    {
        Open(BaseUrl + "/", "search-form");
        if (invalidDates)
        {
            ((IJavaScriptExecutor)Driver).ExecuteScript(
                "arguments[1].value = arguments[0].value;",
                Find("[name=checkIn]"), Find("[name=checkOut]"));
        }
        Find("[data-booking-search] button").Click();
        var text = Wait.Until(_ =>
        {
            var current = Find("[data-booking-message]").Text;
            return string.IsNullOrWhiteSpace(current) || current == "Đang tìm phòng..." ? null : current;
        })!;
        Step("search-result");
        return text;
    }

    private void SearchAndSelectRoom()
    {
        var text = Search();
        Assert.True(Driver.FindElements(By.CssSelector(".room-result-card")).Count > 0,
            "Cần có hạng phòng trước khi bấm Đặt phòng. Giao diện trả về: " + text);
        Button("Đặt phòng").Click();
    }

    private void Reception() { Login("letan"); Dashboard(); }
    private void Operation(string label, string code)
    {
        Reception();
        Open(BaseUrl + "/Demo/Operations", "front-desk");
        Find("[data-search]").SendKeys(code);
        Assert.Single(Driver.FindElements(By.CssSelector(".demo-card")));
        Button(label).Click();
        Assert.True(Visible("dialog[open]").Displayed);
        Step("operation-dialog");
    }

    private void SubmitOperation(string code)
    {
        Button("Xác nhận mô phỏng").Click();
        Message(code);
        Step("operation-saved");
    }

    [TcFact("TC-UI-FE-001", "Đăng nhập đúng", Steps = "Nhập tài khoản khách hợp lệ rồi đăng nhập", Expected = "Vào dashboard khách hàng")]
    public void CustomerLogin()
    {
        Login();
        Dashboard();
        Assert.Contains("Chào mừng bạn trở lại", Visible("[data-role-home=customer] h1").Text);
        Assert.Equal("Khách hàng", Visible("[data-user-role]").Text);
    }

    [TcFact("TC-UI-FE-002", "Đăng nhập sai mật khẩu", Steps = "Nhập tài khoản khách với mật khẩu sai", Expected = "Hiện lỗi và ở lại trang đăng nhập")]
    public void InvalidPassword()
    {
        Login(valid: false);
        Assert.Contains("không đúng", Visible("[data-login-form] .auth-feedback").Text);
        Assert.Equal("/Auth/Login", new Uri(Driver.Url).AbsolutePath);
        Step("login-error");
    }

    [TcFact("TC-UI-FE-003", "Điều hướng theo vai trò lễ tân", Steps = "Đăng nhập bằng tài khoản lễ tân rồi kiểm tra sidebar", Expected = "Hiện menu lễ tân và ẩn Đặt phòng của tôi")]
    public void ReceptionMenu()
    {
        Reception();
        Assert.Contains("Đặt phòng lễ tân", Visible("nav a[href$='/Demo/Operations']").Text);
        Assert.False(Find("nav a[href$='/Demo/Bookings']").Displayed);
    }

    [TcFact("TC-UI-FE-004", "Tìm phòng theo ngày hợp lệ", Steps = "Tìm với ngày và số khách mặc định", Expected = "Hiện hạng phòng và giá mỗi đêm")]
    public void ValidRoomSearch()
    {
        var text = Search();
        Assert.StartsWith("Tìm thấy", text);
        Assert.Contains("Giá mỗi đêm", Visible(".room-result-card").Text);
        Assert.False(string.IsNullOrWhiteSpace(Visible(".room-price strong").Text));
        Step("room-price");
    }

    [TcFact("TC-UI-FE-005", "Từ chối khoảng ngày sai", Steps = "Chọn ngày trả bằng ngày nhận rồi tìm phòng", Expected = "Hiện lỗi ngày trả phòng phải sau ngày nhận")]
    public void InvalidRoomDates()
    {
        Assert.Contains("Ngày trả phòng phải sau ngày nhận phòng", Search(invalidDates: true));
        Assert.Empty(Driver.FindElements(By.CssSelector(".room-result-card")));
    }

    [TcFact("TC-UI-FE-006", "Nhắc khách đăng nhập trước khi đặt", Steps = "Tìm phòng khi chưa đăng nhập rồi bấm Đặt phòng", Expected = "Hiện yêu cầu đăng nhập để đặt")]
    public void GuestCannotBook()
    {
        SearchAndSelectRoom();
        Assert.Contains("Vui lòng đăng nhập", Find("[data-booking-message]").Text);
        Step("login-required");
    }

    [TcFact("TC-UI-FE-007", "Khách hàng giữ phòng thành công", Steps = "Đăng nhập khách, tìm phòng rồi bấm Đặt phòng", Expected = "Hiện mã booking và trạng thái giữ chỗ")]
    public void CustomerCreatesHold()
    {
        Login();
        Dashboard();
        SearchAndSelectRoom();
        var result = Wait.Until(_ =>
        {
            var current = Find("[data-booking-message]").Text;
            return current == "Đang gửi yêu cầu..." ? null : current;
        })!;
        Step("booking-result");
        Assert.Matches(@"Đã giữ phòng\. Mã đặt phòng: \S+\. Trạng thái: (PendingPayment|Held)\.", result);
    }

    [TcFact("TC-UI-FE-008", "Thanh toán booking mô phỏng", Steps = "Mở booking mẫu, bấm Thanh toán Stripe và xác nhận", Expected = "Booking chuyển từ Chờ thanh toán sang Đã xác nhận")]
    public void DemoPayment()
    {
        Login();
        Dashboard();
        Open(BaseUrl + "/Demo/Bookings", "demo-booking");
        Assert.Equal("Chờ thanh toán", Visible(".demo-card .demo-badge").Text);
        Button("Thanh toán Stripe (demo)").Click();
        Driver.SwitchTo().Alert().Accept();
        Message("Đã mô phỏng thanh toán thành công");
        Assert.Equal("Đã xác nhận", Visible(".demo-card .demo-badge").Text);
        Step("payment-confirmed");
    }

    [TcFact("TC-UI-FE-009", "Nhận phòng mô phỏng", Steps = "Chọn AU-2502, check-in và xác nhận", Expected = "Booking chuyển sang Đang lưu trú")]
    public void DemoCheckIn()
    {
        Operation("Check-in", "AU-2502");
        SubmitOperation("AU-2502");
        Assert.Equal("Đang lưu trú", Visible(".demo-card .demo-badge").Text);
    }

    [TcFact("TC-UI-FE-010", "Trả phòng mô phỏng", Steps = "Chọn AU-2503, check-out và xác nhận", Expected = "Booking chuyển sang Đã trả phòng")]
    public void DemoCheckOut()
    {
        Operation("Check-out", "AU-2503");
        SubmitOperation("AU-2503");
        Assert.Equal("Đã trả phòng", Visible(".demo-card .demo-badge").Text);
    }

    [TcFact("TC-UI-FE-011", "Gia hạn lưu trú mô phỏng", Steps = "Đổi ngày trả AU-2503 từ 21/12 sang 22/12/2026 rồi xác nhận", Expected = "Hiện ngày trả mới và tổng tiền 8.400.000 đồng")]
    public void DemoExtend()
    {
        Operation("Gia hạn", "AU-2503");
        ((IJavaScriptExecutor)Driver).ExecuteScript("arguments[0].value = '2026-12-22';", Find("[data-dialog-input]"));
        SubmitOperation("AU-2503");
        var card = Visible(".demo-card").Text;
        Assert.Contains("22/12/2026", card);
        Assert.Contains("8.400.000", card);
    }

    [TcFact("TC-UI-FE-012", "Đổi sang phòng trống sạch cùng hạng", Steps = "Mở thao tác đổi phòng cho AU-2503 và kiểm tra phòng cùng hạng", Expected = "Có thể chọn phòng trống sạch cùng hạng và booking hiển thị số phòng mới")]
    public void DemoChangeRoom()
    {
        Operation("Đổi phòng", "AU-2503");
        Assert.Contains("Executive Suite", Visible(".demo-card h3").Text);
        Open(BaseUrl + "/Demo/Rooms", "inspect-room-inventory");
        var cleanSuites = Driver.FindElements(By.CssSelector(".demo-room"))
            .Where(room => room.Text.Contains("Executive Suite") && room.Text.Contains("Trống sạch")).ToList();
        var inventory = string.Join(" | ", Driver.FindElements(By.CssSelector(".demo-room"))
            .Select(room => room.Text.ReplaceLineEndings(" / ")));
        Assert.True(cleanSuites.Count > 0, "Dữ liệu demo thiếu Executive Suite trống sạch. Sơ đồ: " + inventory);
        var number = cleanSuites[0].FindElement(By.TagName("h3")).Text.Split(' ').Last();
        Operation("Đổi phòng", "AU-2503");
        Find("[data-dialog-input]").SendKeys(number);
        SubmitOperation("AU-2503");
        Assert.Contains("Phòng " + number, Visible(".demo-card h3").Text);
    }

    [TcFact("TC-UI-FE-013", "Cập nhật phòng đã dọn", Steps = "Đánh dấu phòng 102 đã dọn sạch", Expected = "Phòng chuyển từ Cần dọn sang Trống sạch")]
    public void DemoCleaning()
    {
        Reception();
        Open(BaseUrl + "/Demo/Rooms", "room-board");
        Assert.Contains("Cần dọn", Room("102").Text);
        Room("102").FindElements(By.TagName("button")).Single(e => e.Text == "Đã dọn sạch").Click();
        Message("102");
        Assert.Contains("Trống sạch", Room("102").Text);
        Step("room-clean");
    }

    [TcFact("TC-UI-FE-014", "Báo và xử lý sự cố mô phỏng", Steps = "Báo sự cố phòng 101 rồi đánh dấu đã xử lý", Expected = "Sự cố mới đổi từ Đang xử lý sang Đã xử lý")]
    public void DemoIncident()
    {
        Reception();
        Open(BaseUrl + "/Demo/Rooms", "room-board");
        Room("101").FindElements(By.TagName("button")).Single(e => e.Text == "Báo sự cố").Click();
        const string description = "Đèn đầu giường không sáng";
        Visible("[name=description]").SendKeys(description);
        Step("incident-form");
        Button("Ghi nhận mô phỏng").Click();
        var incident = Incident(description);
        Assert.Contains("Đang xử lý", incident.Text);
        incident.FindElement(By.TagName("button")).Click();
        Message("Đã cập nhật sự cố mẫu");
        Assert.Contains("Đã xử lý", Incident(description).Text);
        Step("incident-resolved");
    }

    private IWebElement Room(string number) => Driver.FindElements(By.CssSelector(".demo-room"))
        .Single(e => e.FindElement(By.TagName("h3")).Text == "Phòng " + number);
    private IWebElement Incident(string description) => Driver.FindElements(By.CssSelector(".demo-incident"))
        .Single(e => e.Text.Contains(description));
}
