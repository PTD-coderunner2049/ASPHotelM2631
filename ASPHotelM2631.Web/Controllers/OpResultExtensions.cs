using ASPHotelM2631.Application.Common;
using Microsoft.AspNetCore.Mvc;

namespace ASPHotelM2631.Web.Controllers;

internal static class OpResultExtensions
{
    public static IActionResult ToActionResult<T>(this ControllerBase controller, OpResult<T> result) => result.Status switch
    {
        OpStatus.Ok => controller.Ok(result.Data),
        OpStatus.Invalid => controller.BadRequest(new { message = result.Error }),
        OpStatus.NotFound => controller.NotFound(new { message = result.Error }),
        _ => controller.Conflict(new { message = result.Error })
    };
}