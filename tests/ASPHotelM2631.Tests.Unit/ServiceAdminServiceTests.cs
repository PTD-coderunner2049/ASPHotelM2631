using ASPHotelM2631.Application.Admin.Services;
using ASPHotelM2631.Application.Common;
using Xunit;

namespace ASPHotelM2631.Tests.Unit;

public sealed class ServiceAdminServiceTests
{
    private readonly ServiceStore _store = new();

    [TcTheory("TC-SERVICE-UNIT-001", "Từ chối tên dịch vụ trống hoặc đơn giá âm", Steps = "Tạo dịch vụ với tên rỗng, tên toàn khoảng trắng hoặc giá âm", Expected = "Trả Invalid và không lưu dịch vụ")]
    [InlineData(null, 100)]
    [InlineData("  ", 100)]
    [InlineData("Giặt là", -1)]
    public async Task InvalidServiceIsNotSaved(string? name, int price)
    {
        var result = await new ServiceAdminService(_store).CreateAsync(new(name, null, price));

        Assert.Equal(OpStatus.Invalid, result.Status);
        Assert.Null(_store.Saved);
    }

    [TcFact("TC-SERVICE-UNIT-002", "Chặn tên dịch vụ trùng sau khi bỏ khoảng trắng", Steps = "Tạo dịch vụ trùng tên với khoảng trắng hai đầu", Expected = "Trả Conflict và không ghi đè dịch vụ")]
    public async Task DuplicateNameIsNotSaved()
    {
        var result = await new ServiceAdminService(_store).CreateAsync(new("  Giặt là  ", null, 50_000));

        Assert.Equal(OpStatus.Conflict, result.Status);
        Assert.Null(_store.Saved);
    }

    [TcFact("TC-SERVICE-UNIT-003", "Cho phép cập nhật dịch vụ với tên hiện tại", Steps = "Cập nhật giá dịch vụ 7 với tên hiện tại có khoảng trắng hai đầu", Expected = "Giữ nguyên mã, chuẩn hóa tên và cập nhật đơn giá")]
    public async Task UpdateKeepsOwnNameAndSavesNewPrice()
    {
        var result = await new ServiceAdminService(_store).UpdateAsync(7, new("  Giặt là  ", "Theo kg", 80_000));

        Assert.Equal(OpStatus.Ok, result.Status);
        Assert.Equal(new ServiceDto(7, "Giặt là", "Theo kg", 80_000, true), _store.Saved);
        Assert.Equal(_store.Saved, result.Data);
    }

    private sealed class ServiceStore : IServiceAdminStore
    {
        public ServiceDto? Saved { get; private set; }

        public Task<bool> NameExistsAsync(string name, int? excludingId = null) =>
            Task.FromResult(name == "Giặt là" && excludingId != 7);

        public Task<OpResult<ServiceDto>> SaveAsync(int? id, ServiceRequest request)
        {
            Saved = new(id ?? 8, request.Name!, request.Description, request.UnitPrice, true);
            return Task.FromResult(OpResult<ServiceDto>.Ok(Saved));
        }

        public Task<IReadOnlyList<ServiceDto>> ListAsync(bool? active, string? name) => throw new NotSupportedException();
        public Task<ServiceDto?> GetAsync(int id) => throw new NotSupportedException();
        public Task<OpResult<ServiceDto>> SetStatusAsync(int id, bool active) => throw new NotSupportedException();
        public Task<OpResult<bool>> DeleteAsync(int id) => throw new NotSupportedException();
    }
}
