using ASPHotelM2631.Application.Common;

namespace ASPHotelM2631.Application.Rooms;

public interface IRoomOperationService
{
    Task<IReadOnlyList<RoomBoardItem>> GetBoardAsync();
    Task<RoomOperationDetailDto?> GetDetailAsync(int roomId);
    Task<IReadOnlyList<RoomStatusDto>> GetCleaningListAsync();
    Task<OpResult<RoomStatusDto>> SetCleaningStatusAsync(int roomId, UpdateRoomStatusRequest request);
    Task<OpResult<IncidentDto>> ReportAsync(int roomId, ReportIncidentRequest request, string userId);
    Task<OpResult<IncidentDto>> UpdateAsync(int incidentId, UpdateIncidentRequest request);
    Task<IReadOnlyList<IncidentDto>> ListIncidentsAsync(bool openOnly);
    Task<OpResult<IncidentDto>> ResolveAsync(int incidentId, ResolveIncidentRequest request);
}
