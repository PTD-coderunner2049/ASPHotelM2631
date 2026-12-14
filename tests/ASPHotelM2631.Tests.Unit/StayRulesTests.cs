using ASPHotelM2631.Application.Rooms;
using Xunit;

namespace ASPHotelM2631.Tests.Unit;

public sealed class StayRulesTests
{
    [TcTheory("TC-STAY-RULES-001", "Số đêm hợp lệ được tính theo ngày nhận và trả phòng", Steps = "Kiểm tra kỳ ở 1 và 30 đêm", Expected = "Chấp nhận và trả lại đúng số đêm")]
    [InlineData(1)]
    [InlineData(30)]
    public void ValidStayReturnsNightCount(int days)
    {
        var checkIn = StayRules.Today().AddDays(2);
        var error = StayRules.Validate(checkIn, checkIn.AddDays(days), 2, out var nights);

        Assert.Null(error);
        Assert.Equal(days, nights);
    }

    [TcTheory("TC-STAY-RULES-002", "Từ chối ngày trả phòng sai thứ tự hoặc vượt giới hạn", Steps = "Kiểm tra ngày trả trước, cùng ngày và sau 31 đêm", Expected = "Cả ba khoảng ngày đều bị từ chối")]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(31)]
    public void InvalidDurationIsRejected(int days)
    {
        var checkIn = StayRules.Today().AddDays(2);
        Assert.NotNull(StayRules.Validate(checkIn, checkIn.AddDays(days), 2, out _));
    }

    [TcTheory("TC-STAY-RULES-003", "Từ chối số khách ngoài khoảng cho phép", Steps = "Kiểm tra số khách bằng 0 và 16", Expected = "Cả hai số khách đều bị từ chối")]
    [InlineData(0)]
    [InlineData(16)]
    public void InvalidGuestCountIsRejected(int guests) =>
        Assert.NotNull(StayRules.Validate(null, null, guests, out _));

    [TcFact("TC-STAY-RULES-004", "Từ chối ngày nhận phòng trong quá khứ", Steps = "Dùng hôm qua làm ngày nhận phòng", Expected = "Ngày nhận phòng bị từ chối")]
    public void PastCheckInIsRejected()
    {
        var today = StayRules.Today();
        Assert.NotNull(StayRules.Validate(today.AddDays(-1), today.AddDays(1), 2, out _));
    }

    [TcTheory("TC-STAY-RULES-005", "Từ chối khoảng ngày thiếu một đầu", Steps = "Lần lượt bỏ trống ngày nhận và ngày trả", Expected = "Cả hai khoảng ngày đều bị từ chối")]
    [InlineData(true)]
    [InlineData(false)]
    public void IncompleteDateRangeIsRejected(bool hasCheckIn)
    {
        var day = StayRules.Today().AddDays(2);
        Assert.NotNull(StayRules.Validate(hasCheckIn ? day : null, hasCheckIn ? null : day, 2, out _));
    }
}
