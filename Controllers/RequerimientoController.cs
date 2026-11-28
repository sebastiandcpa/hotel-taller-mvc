using System.Security.Claims;
using HotelTaller.Data;
using HotelTaller.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HotelTaller.Controllers;

[Authorize(Roles = "Operario")]
public sealed class RequerimientoController(TallerRepository taller) : Controller
{
    [HttpGet]
    public IActionResult Nuevo() => View();

    [HttpGet("/api/requerimientos/materiales")]
    public async Task<IActionResult> ConsultarMateriales(CancellationToken cancellation) =>
        Ok(await taller.Catalog(cancellation));

    [HttpPost("/api/requerimientos")]
    public async Task<IActionResult> Generar([FromBody] NuevoRequerimiento? input, CancellationToken cancellation)
    {
        if (!ModelState.IsValid || input is null)
            return BadRequest(new { mensaje = "Revisa los datos ingresados." });
        var operario = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (operario is null)
            return Unauthorized();
        try { return Ok(await taller.Save(operario, input, cancellation)); }
        catch (ReglaException ex) { return StatusCode(ex.Estado, new { mensaje = ex.Message }); }
    }
}
