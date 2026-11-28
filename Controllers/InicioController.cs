using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HotelTaller.Controllers;

[Authorize]
public sealed class InicioController : Controller
{
    public IActionResult Index() => View();

    [AllowAnonymous]
    public IActionResult Error()
    {
        Response.StatusCode = 500;
        return View();
    }
}
