using ASPHotelM2631.Application.Common;

namespace ASPHotelM2631.Application.RoomServices;

public sealed record ServiceCatalogItem(int ServiceId, string Name, decimal UnitPrice);
public sealed record RecordServiceRequest(int ServiceId, int Quantity);
public sealed record UpdateServiceRequest(int Quantity);
public sealed record ServiceLine(int ServiceUsageId, int ServiceId, string ServiceName, int? RoomId,
    string? RoomNumber, int Quantity, decimal UnitPrice, DateTime UsedAt, bool IsVoided)
{
    public decimal Amount => Quantity * UnitPrice;
}
public sealed record RoomServiceBill(string BookingCode, decimal RoomAmount, decimal ServiceAmount,
    int? InvoiceId, IReadOnlyList<ServiceLine> Lines)
{
    public decimal TotalAmount => RoomAmount + ServiceAmount;
}
public sealed record ServiceHistoryItem(string BookingCode, int GuestId, string GuestName, ServiceLine Line);
public sealed record ServiceHistoryPage(IReadOnlyList<ServiceHistoryItem> Items, int Total, int Page, int PageSize);

public interface IRoomServiceStore
{
    Task<IReadOnlyList<ServiceCatalogItem>> CatalogAsync(CancellationToken cancellationToken);
    Task<OpResult<RoomServiceBill>> BillAsync(string code, CancellationToken cancellationToken);
    Task<OpResult<ServiceLine>> RecordAsync(string code, RecordServiceRequest request, CancellationToken cancellationToken);
    Task<OpResult<ServiceLine>> ChangeQuantityAsync(string code, int id, int quantity, CancellationToken cancellationToken);
    Task<OpResult<ServiceLine>> VoidAsync(string code, int id, CancellationToken cancellationToken);
    Task<ServiceHistoryPage> HistoryAsync(int? roomId, int? guestId, int page, int pageSize, CancellationToken cancellationToken);
}
