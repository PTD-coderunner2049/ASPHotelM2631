using ASPHotelM2631.Application.Common;

namespace ASPHotelM2631.Application.Admin.Staff;

public sealed record StaffDto(
    string Id, string FullName, string Email, string? Phone, string Role, bool IsActive);

public sealed record StaffCreateRequest(
    string? FullName, string? Email, string? Phone, string? Role);

public sealed record StaffUpdateRequest(
    string? FullName, string? Phone, string? Email);

public sealed record StaffRoleRequest(string? Role);
public sealed record StaffStatusRequest(bool IsActive);
public sealed record TemporaryPasswordDto(StaffDto Staff, string TemporaryPassword);
