using ASPHotelM2631.Application.Common;

namespace ASPHotelM2631.Application.Stays;

public interface IStayStore
{
    Task<IReadOnlyList<StayDto>> SearchAsync(string? status, string? keyword);
    Task<OpResult<StayDto>> GetAsync(string code);
    Task<OpResult<StayDto>> UpdateGuestAsync(string code, GuestInfoRequest request);
    Task<OpResult<StayDto>> CheckInAsync(string code, int? roomId, DateOnly today, DateTime nowUtc);
    Task<OpResult<StayDto>> CheckOutAsync(string code, decimal collected, string method, DateTime nowUtc);
    Task<OpResult<StayDto>> ExtendAsync(string code, DateOnly newCheckOut, DateOnly today);
    Task<OpResult<StayDto>> ChangeRoomAsync(string code, int roomId, DateOnly today);
}