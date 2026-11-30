using ASPHotelM2631.Application.Common;

namespace ASPHotelM2631.Application.Stays;

public interface IStayService
{
    Task<IReadOnlyList<StayDto>> SearchAsync(string? status, string? keyword);
    Task<OpResult<StayDto>> GetAsync(string code);
    Task<OpResult<StayDto>> UpdateGuestAsync(string code, GuestInfoRequest request);
    Task<OpResult<StayDto>> CheckInAsync(string code, CheckInRequest request);
    Task<OpResult<StayDto>> CheckOutAsync(string code, CheckOutRequest request);
    Task<OpResult<StayDto>> ExtendAsync(string code, ExtendStayRequest request);
    Task<OpResult<StayDto>> ChangeRoomAsync(string code, ChangeRoomRequest request);
}