namespace HotelTaller.Models;

public record Cliente(int Id, string Nombres, string Apellidos);
public record NuevoCliente(string? Nombres, string? Apellidos);
public record Habitacion(int Id, string Numero, string Tipo, decimal Tarifa, string Estado);
public record DetalleHabitacion(int HabitacionId, string? Huesped);
public record NuevaReserva(Guid Solicitud, int ClienteId, DateOnly Llegada, DateOnly Salida,
    List<DetalleHabitacion>? Habitaciones);
public record ReservaGenerada(int Numero, int Dias, decimal Subtotal, decimal Igv, decimal Total);
public record Material(int Id, string Codigo, string Nombre, string Marca);
public record DetalleMaterial(int MaterialId, int Cantidad);
public record NuevoRequerimiento(Guid Solicitud, List<DetalleMaterial>? Materiales);
public record RequerimientoGenerado(int Numero);

public sealed class ReglaException(string mensaje, int estado = 400) : Exception(mensaje)
{
    public int Estado { get; } = estado;
}
