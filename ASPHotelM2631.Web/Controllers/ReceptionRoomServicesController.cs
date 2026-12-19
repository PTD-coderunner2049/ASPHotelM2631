using ASPHotelM2631.Application.Common;
using ASPHotelM2631.Application.RoomServices;
using ASPHotelM2631.Domain.Constants;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ASPHotelM2631.Web.Controllers;

[ApiController]
[Authorize(Roles = RoleNames.Receptionist)]
[Route("api/reception")]
public sealed class ReceptionRoomServicesController(RoomServiceService services) : ControllerBase
{
    [HttpGet("service-catalog")]
    public Task<IReadOnlyList<ServiceCatalogItem>> Catalog(CancellationToken token) =>
        services.CatalogAsync(token);

    [HttpGet("bookings/{code}/services")]
    public async Task<IActionResult> Bill(string code, CancellationToken token) =>
        this.ToActionResult(await services.BillAsync(code, token));

    [HttpPost("bookings/{code}/services")]
    public async Task<IActionResult> Record(string code, RecordServiceRequest request, CancellationToken token)
    {
        var result = await services.RecordAsync(code, request, token);
        return result.Status == OpStatus.Ok ? StatusCode(StatusCodes.Status201Created, result.Data) : this.ToActionResult(result);
    }

    [HttpPut("bookings/{code}/services/{id:int}")]
    public async Task<IActionResult> ChangeQuantity(string code, int id, UpdateServiceRequest request, CancellationToken token) =>
        this.ToActionResult(await services.ChangeQuantityAsync(code, id, request.Quantity, token));

    [HttpDelete("bookings/{code}/services/{id:int}")]
    public async Task<IActionResult> Void(string code, int id, CancellationToken token) =>
        this.ToActionResult(await services.VoidAsync(code, id, token));

    [HttpGet("service-history")]
    public async Task<IActionResult> History([FromQuery] int? roomId, [FromQuery] int? guestId,
        CancellationToken token, [FromQuery] int page = 1, [FromQuery] int pageSize = 20) =>
        this.ToActionResult(await services.HistoryAsync(roomId, guestId, page, pageSize, token));
}
