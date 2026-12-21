using ASPHotelM2631.Application.Common;
using ASPHotelM2631.Domain.Entities;

namespace ASPHotelM2631.Application.Rooms;

public interface IRoomOperationStore
{
    Task<IReadOnlyList<RoomBoardItem>> GetBoardAsync(DateOnly today);
    Task<RoomOperationDetailDto?> GetDetailAsync(int roomId);
    Task<IReadOnlyList<RoomStatusDto>> GetCleaningListAsync();
    Task<OpResult<RoomStatusDto>> SetCleaningStatusAsync(int roomId, RoomStatus target);
    Task<OpResult<IncidentDto>> ReportAsync(
        int roomId, string description, bool blocksRoom, string userId, DateTime nowUtc);
    Task<OpResult<IncidentDto>> UpdateAsync(
        int incidentId, string description, bool blocksRoom, DateTime nowUtc);
    Task<IReadOnlyList<IncidentDto>> ListIncidentsAsync(bool openOnly);
    Task<OpResult<IncidentDto>> ResolveAsync(int incidentId, string resolution, DateTime nowUtc);
}
