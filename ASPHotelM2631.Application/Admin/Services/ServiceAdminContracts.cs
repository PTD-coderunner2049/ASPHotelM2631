using ASPHotelM2631.Application.Common;
namespace ASPHotelM2631.Application.Admin.Services;

public sealed record ServiceRequest(string? Name, string? Description, decimal UnitPrice);
public sealed record ServiceDto(int ServiceId, string Name, string? Description, decimal UnitPrice, bool IsActive);
public sealed record ServiceStatusRequest(bool IsActive);
