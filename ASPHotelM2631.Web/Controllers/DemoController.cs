using Microsoft.AspNetCore.Mvc;

namespace ASPHotelM2631.Web.Controllers;

public sealed class DemoController : Controller
{
    public IActionResult Bookings() => View();
    public IActionResult Operations() => View();
    public IActionResult Rooms() => View();
    public IActionResult Permissions() => View();
    public IActionResult Finance() => View();
    public IActionResult Staff() => View();
}
