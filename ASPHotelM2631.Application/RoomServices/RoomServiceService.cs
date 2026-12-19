using ASPHotelM2631.Application.Common;

namespace ASPHotelM2631.Application.RoomServices;

public sealed class RoomServiceService(IRoomServiceStore store)
{
    public Task<IReadOnlyList<ServiceCatalogItem>> CatalogAsync(CancellationToken token) =>
        store.CatalogAsync(token);

    public Task<OpResult<RoomServiceBill>> BillAsync(string code, CancellationToken token) =>
        store.BillAsync(Normalize(code), token);

    public Task<OpResult<ServiceLine>> RecordAsync(string code, RecordServiceRequest request, CancellationToken token) =>
        request.ServiceId > 0 && ValidQuantity(request.Quantity)
            ? store.RecordAsync(Normalize(code), request, token)
            : Task.FromResult(OpResult<ServiceLine>.Invalid("Cần mã dịch vụ hợp lệ và số lượng từ 1 đến 100."));

    public Task<OpResult<ServiceLine>> ChangeQuantityAsync(string code, int id, int quantity, CancellationToken token) =>
        ValidQuantity(quantity)
            ? store.ChangeQuantityAsync(Normalize(code), id, quantity, token)
            : Task.FromResult(OpResult<ServiceLine>.Invalid("Số lượng dịch vụ phải từ 1 đến 100."));

    public Task<OpResult<ServiceLine>> VoidAsync(string code, int id, CancellationToken token) =>
        store.VoidAsync(Normalize(code), id, token);

    public async Task<OpResult<ServiceHistoryPage>> HistoryAsync(int? roomId, int? guestId, int page, int pageSize,
        CancellationToken token)
    {
        if ((roomId is null && guestId is null) || roomId is <= 0 || guestId is <= 0)
            return OpResult<ServiceHistoryPage>.Invalid("Cần mã phòng hoặc mã khách hợp lệ.");
        if (page < 1 || pageSize is < 1 or > 100 || (long)(page - 1) * pageSize > int.MaxValue)
            return OpResult<ServiceHistoryPage>.Invalid("Tham số phân trang không hợp lệ.");
        return OpResult<ServiceHistoryPage>.Ok(await store.HistoryAsync(roomId, guestId, page, pageSize, token));
    }

    private static bool ValidQuantity(int quantity) => quantity is >= 1 and <= 100;
    private static string Normalize(string code) => code.Trim().ToUpperInvariant();
}
