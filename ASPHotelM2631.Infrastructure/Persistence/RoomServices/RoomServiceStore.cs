using System.Data;
using ASPHotelM2631.Application.Common;
using ASPHotelM2631.Application.RoomServices;
using ASPHotelM2631.Domain.Entities;
using ASPHotelM2631.Infrastructure.Persistence.Bookings;
using Microsoft.EntityFrameworkCore;

namespace ASPHotelM2631.Infrastructure.Persistence.RoomServices;

public sealed class RoomServiceStore(AppDbContext db, TimeProvider clock) : IRoomServiceStore
{
    public async Task<IReadOnlyList<ServiceCatalogItem>> CatalogAsync(CancellationToken cancellationToken) =>
        await db.Services.AsNoTracking().Where(service => service.IsActive)
            .OrderBy(service => service.Name).ThenBy(service => service.ServiceId)
            .Select(service => new ServiceCatalogItem(service.ServiceId, service.Name, service.UnitPrice))
            .ToListAsync(cancellationToken);

    public async Task<OpResult<RoomServiceBill>> BillAsync(string code, CancellationToken cancellationToken)
    {
        var booking = await db.Bookings.AsNoTracking().Where(item => item.Code == code)
            .Select(item => new { item.Id, item.Code, item.TotalAmount }).SingleOrDefaultAsync(cancellationToken);
        if (booking is null)
            return OpResult<RoomServiceBill>.NotFound("Không tìm thấy booking.");

        var invoice = await db.Invoices.AsNoTracking().Where(item => item.BookingId == booking.Id)
            .Select(item => new { item.InvoiceId, item.RoomAmount, item.ServiceAmount })
            .SingleOrDefaultAsync(cancellationToken);
        var usages = await WithDetails(db.ServiceUsages.AsNoTracking().Where(usage => usage.BookingId == booking.Id))
            .OrderBy(usage => usage.UsedAt).ThenBy(usage => usage.ServiceUsageId)
            .ToListAsync(cancellationToken);
        var lines = usages.Select(Describe).ToList();
        return OpResult<RoomServiceBill>.Ok(new RoomServiceBill(booking.Code, invoice?.RoomAmount ?? booking.TotalAmount,
            invoice?.ServiceAmount ?? lines.Where(line => !line.IsVoided).Sum(line => line.Amount),
            invoice?.InvoiceId, lines));
    }

    public Task<OpResult<ServiceLine>> RecordAsync(string code, RecordServiceRequest request, CancellationToken cancellationToken) =>
        EditBookingAsync(code, async booking =>
        {
            var service = await db.Services.AsNoTracking().SingleOrDefaultAsync(
                item => item.ServiceId == request.ServiceId && item.IsActive, cancellationToken);
            if (service is null)
                return null;
            var usage = new ServiceUsage
            {
                Booking = booking,
                RoomId = booking.RoomId,
                ServiceId = service.ServiceId,
                Quantity = request.Quantity,
                UnitPrice = service.UnitPrice,
                UsedAt = clock.GetUtcNow().UtcDateTime
            };
            db.ServiceUsages.Add(usage);
            return usage;
        }, "Không tìm thấy dịch vụ đang hoạt động.", cancellationToken);

    public Task<OpResult<ServiceLine>> ChangeQuantityAsync(string code, int id, int quantity, CancellationToken cancellationToken) =>
        ChangeLineAsync(code, id, usage => usage.Quantity = quantity, allowVoided: false, cancellationToken);

    public Task<OpResult<ServiceLine>> VoidAsync(string code, int id, CancellationToken cancellationToken) =>
        ChangeLineAsync(code, id, usage => usage.IsVoided = true, allowVoided: true, cancellationToken);

    public async Task<ServiceHistoryPage> HistoryAsync(int? roomId, int? guestId, int page, int pageSize,
        CancellationToken cancellationToken)
    {
        var query = db.ServiceUsages.AsNoTracking();
        if (roomId is { } room)
            query = query.Where(usage => (usage.RoomId ?? usage.Booking.RoomId) == room);
        if (guestId is { } guest)
            query = query.Where(usage => usage.Booking.GuestId == guest);
        var total = await query.CountAsync(cancellationToken);
        var rows = await WithDetails(query).Include(usage => usage.Booking).ThenInclude(booking => booking.Guest)
            .OrderByDescending(usage => usage.UsedAt).ThenByDescending(usage => usage.ServiceUsageId)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        return new ServiceHistoryPage(rows.Select(usage => new ServiceHistoryItem(usage.Booking.Code,
            usage.Booking.GuestId, usage.Booking.Guest.FullName, Describe(usage))).ToList(), total, page, pageSize);
    }

    private Task<OpResult<ServiceLine>> ChangeLineAsync(string code, int id, Action<ServiceUsage> change,
        bool allowVoided, CancellationToken cancellationToken) =>
        EditBookingAsync(code, async booking =>
        {
            var usage = await db.ServiceUsages.SingleOrDefaultAsync(
                item => item.BookingId == booking.Id && item.ServiceUsageId == id, cancellationToken);
            if (usage is not null && (allowVoided || !usage.IsVoided))
                change(usage);
            return usage;
        }, "Không tìm thấy dòng dịch vụ của booking.", cancellationToken, rejectVoided: !allowVoided);

    private async Task<OpResult<ServiceLine>> EditBookingAsync(string code, Func<Booking, Task<ServiceUsage?>> change,
        string missingUsage, CancellationToken cancellationToken, bool rejectVoided = false)
    {
        var id = await db.Bookings.Where(item => item.Code == code)
            .Select(item => (int?)item.Id).SingleOrDefaultAsync(cancellationToken);
        if (id is null)
            return OpResult<ServiceLine>.NotFound("Không tìm thấy booking.");

        try
        {
            await using var transaction = db.Database.IsRelational()
                ? await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken)
                : null;
            await db.LockBookingForUpdateAsync(id.Value, cancellationToken);

            var booking = await db.Bookings.SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
            if (booking is null)
                return OpResult<ServiceLine>.NotFound("Không tìm thấy booking.");
            if (booking.Status != BookingStatus.CheckedIn || booking.RoomId is null)
                return OpResult<ServiceLine>.Conflict("Chỉ thay đổi dịch vụ khi khách đang lưu trú và đã có phòng.");
            if (await db.Invoices.AnyAsync(invoice => invoice.BookingId == booking.Id, cancellationToken))
                return OpResult<ServiceLine>.Conflict("Booking đã lập hóa đơn.");

            var usage = await change(booking);
            if (usage is null)
                return OpResult<ServiceLine>.NotFound(missingUsage);
            if (rejectVoided && usage.IsVoided)
                return OpResult<ServiceLine>.Conflict("Dòng dịch vụ đã bị hủy.");

            await db.SaveChangesAsync(cancellationToken);
            var saved = await WithDetails(db.ServiceUsages.AsNoTracking())
                .SingleAsync(item => item.ServiceUsageId == usage.ServiceUsageId, cancellationToken);
            if (transaction is not null)
                await transaction.CommitAsync(cancellationToken);
            return OpResult<ServiceLine>.Ok(Describe(saved));
        }
        catch (DbUpdateConcurrencyException)
        {
            return OpResult<ServiceLine>.Conflict("Dữ liệu dịch vụ vừa thay đổi, vui lòng tải lại.");
        }
    }

    private static IQueryable<ServiceUsage> WithDetails(IQueryable<ServiceUsage> query) =>
        query.Include(usage => usage.Room).Include(usage => usage.Service)
            .Include(usage => usage.Booking).ThenInclude(booking => booking.Room);

    private static ServiceLine Describe(ServiceUsage usage)
    {
        var room = usage.Room ?? usage.Booking.Room;
        return new ServiceLine(usage.ServiceUsageId, usage.ServiceId, usage.Service.Name,
            usage.RoomId ?? usage.Booking.RoomId, room?.RoomNumber, usage.Quantity, usage.UnitPrice,
            usage.UsedAt, usage.IsVoided);
    }
}
