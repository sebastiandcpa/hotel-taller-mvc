using HotelTaller.Data;
using HotelTaller.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HotelTaller.Controllers;

[Authorize(Roles = "Recepcion")]
public sealed class ReservaController(HotelRepository hotel) : Controller
{
    [HttpGet]
    public IActionResult Nueva() => View(hotel.TasaIgv);

    [HttpGet("/api/reservas/clientes")]
    public async Task<IActionResult> Clientes(string? q, CancellationToken cancellation) =>
        await Execute(() => hotel.SearchClients(q, cancellation));

    [HttpPost("/api/reservas/clientes")]
    public async Task<IActionResult> AgregarCliente([FromBody] NuevoCliente? input, CancellationToken cancellation) =>
        await Execute(() => hotel.AddClient(input ?? throw InvalidPayload(), cancellation));

    [HttpGet("/api/reservas/habitaciones")]
    public async Task<IActionResult> Habitaciones(DateOnly llegada, DateOnly salida, CancellationToken cancellation) =>
        await Execute(() => hotel.SearchRooms(llegada, salida, cancellation));

    [HttpPost("/api/reservas")]
    public async Task<IActionResult> Grabar([FromBody] NuevaReserva? input, CancellationToken cancellation) =>
        await Execute(() => hotel.Save(input ?? throw InvalidPayload(), cancellation));

    private async Task<IActionResult> Execute<T>(Func<Task<T>> operation)
    {
        if (!ModelState.IsValid)
            return BadRequest(new { mensaje = "Revisa los datos ingresados." });
        try { return Ok(await operation()); }
        catch (ReglaException ex) { return StatusCode(ex.Estado, new { mensaje = ex.Message }); }
    }

    private static ReglaException InvalidPayload() => new("Revisa los datos ingresados.");
}
