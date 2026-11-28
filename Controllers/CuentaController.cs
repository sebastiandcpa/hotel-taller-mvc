using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HotelTaller.Controllers;

public sealed class CuentaController(IConfiguration configuration) : Controller
{
    [HttpGet]
    public IActionResult Entrar() => User.Identity?.IsAuthenticated == true
        ? RedirectToAction("Index", "Inicio")
        : View();

    [HttpPost]
    public async Task<IActionResult> Entrar(string? usuario, string? clave)
    {
        var identity = usuario?.Trim().ToLowerInvariant() switch
        {
            "recepcion" => (Nombre: "Recepción", Codigo: "RC001", Rol: "Recepcion"),
            "operario" => (Nombre: "Operario de taller", Codigo: "OP001", Rol: "Operario"),
            _ => (Nombre: "", Codigo: "", Rol: "")
        };
        var expected = configuration["Demo:Password"] ?? "";
        if (identity.Codigo.Length == 0 || expected.Length == 0 || clave is null ||
            !CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(clave), Encoding.UTF8.GetBytes(expected)))
        {
            ModelState.AddModelError("", "Usuario o contraseña incorrectos.");
            return View();
        }

        var scheme = CookieAuthenticationDefaults.AuthenticationScheme;
        var claims = new[] { new Claim(ClaimTypes.Name, identity.Nombre),
            new Claim(ClaimTypes.NameIdentifier, identity.Codigo), new Claim(ClaimTypes.Role, identity.Rol) };
        await HttpContext.SignInAsync(scheme, new ClaimsPrincipal(new ClaimsIdentity(claims, scheme)));
        return RedirectToAction("Index", "Inicio");
    }

    [Authorize]
    [HttpPost]
    public async Task<IActionResult> Salir()
    {
        await HttpContext.SignOutAsync();
        return RedirectToAction(nameof(Entrar));
    }

    public IActionResult Denegado()
    {
        Response.StatusCode = 403;
        return View();
    }
}
