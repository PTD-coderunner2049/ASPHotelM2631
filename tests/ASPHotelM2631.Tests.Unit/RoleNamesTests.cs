using ASPHotelM2631.Domain.Constants;
using Xunit;

namespace ASPHotelM2631.Tests.Unit;

public class RoleNamesTests
{
    [TcFact("TC-ROLE-001", "RoleNames.All chứa đúng 3 vai trò của sản phẩm", Priority = TcMeta.High,
        Steps = "Đọc RoleNames.All", Expected = "Đúng 3 giá trị: KhachHang, LeTan, Admin")]
    public void All_ContainsExactlyThreeDistinctRoles()
    {
        var expected = new[] { "KhachHang", "LeTan", "Admin" };

        Assert.Equal(3, RoleNames.All.Length);
        Assert.Equal(3, RoleNames.All.Distinct().Count());
        foreach (var role in expected) Assert.Contains(role, RoleNames.All);
    }
}
