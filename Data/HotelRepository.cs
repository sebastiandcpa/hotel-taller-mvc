using HotelTaller.Models;
using Npgsql;
using static HotelTaller.Data.Database;

namespace HotelTaller.Data;

public sealed class HotelRepository(NpgsqlDataSource database, IConfiguration settings)
{
    public decimal TasaIgv { get; } = settings.GetValue("Hotel:TasaIgv", 0.18m);
    private const string Availability = """
        SELECT h.id, h.numero, h.tipo, h.tarifa,
            CASE WHEN h.estado <> 'Disponible' THEN h.estado
                 WHEN EXISTS (
                     SELECT 1 FROM reserva_detalles d JOIN reservas r ON r.numero = d.reserva_numero
                     WHERE d.habitacion_id = h.id AND d.estado = 'Ocupado'
                       AND r.llegada < @salida AND @llegada < r.salida
                 ) THEN 'Ocupado'
                 WHEN EXISTS (
                     SELECT 1 FROM reserva_detalles d JOIN reservas r ON r.numero = d.reserva_numero
                     WHERE d.habitacion_id = h.id AND r.llegada < @salida AND @llegada < r.salida
                 ) THEN 'Reservado' ELSE 'Disponible' END
        FROM habitaciones h
        """;

    public async Task<List<Cliente>> SearchClients(string? query, CancellationToken cancellation)
    {
        query = query?.Trim();
        if (string.IsNullOrEmpty(query))
            throw new ReglaException("Ingresa el código, nombre o apellido del cliente.");
        await using var connection = await database.OpenConnectionAsync(cancellation);
        await using var command = Command(connection, null, """
            SELECT id, nombres, apellidos FROM clientes
            WHERE id::text = @query OR strpos(
                lower(translate(nombres || ' ' || apellidos, 'ÁÉÍÓÚÜáéíóúü', 'AEIOUUaeiouu')),
                lower(translate(@query, 'ÁÉÍÓÚÜáéíóúü', 'AEIOUUaeiouu'))) > 0
            ORDER BY apellidos, nombres LIMIT 40
            """, ("query", query));
        await using var rows = await command.ExecuteReaderAsync(cancellation);
        var clients = new List<Cliente>();
        while (await rows.ReadAsync(cancellation))
            clients.Add(new(rows.GetInt32(0), rows.GetString(1), rows.GetString(2)));
        return clients;
    }

    public async Task<Cliente> AddClient(NuevoCliente input, CancellationToken cancellation)
    {
        var nombres = Name(input.Nombres, "los nombres", 80);
        var apellidos = Name(input.Apellidos, "los apellidos", 80);
        await using var connection = await database.OpenConnectionAsync(cancellation);
        await using var command = Command(connection, null, """
            INSERT INTO clientes (nombres, apellidos) VALUES (@nombres, @apellidos) RETURNING id
            """, ("nombres", nombres), ("apellidos", apellidos));
        var id = (int)(await command.ExecuteScalarAsync(cancellation))!;
        return new(id, nombres, apellidos);
    }

    public async Task<List<Habitacion>> SearchRooms(DateOnly llegada, DateOnly salida, CancellationToken cancellation)
    {
        Days(llegada, salida);
        await using var connection = await database.OpenConnectionAsync(cancellation);
        await using var command = Command(connection, null, Availability + "\nORDER BY h.numero",
            ("llegada", llegada), ("salida", salida));
        return await ReadRooms(command, cancellation);
    }

    public async Task<ReservaGenerada> Save(NuevaReserva input, CancellationToken cancellation)
    {
        if (input.Solicitud == Guid.Empty || input.ClienteId <= 0)
            throw new ReglaException("Selecciona un cliente para la reserva.");

        var dias = Days(input.Llegada, input.Salida);
        if (input.Habitaciones is not { Count: > 0 and <= 50 })
            throw new ReglaException("Agrega entre 1 y 50 habitaciones.");
        if (input.Habitaciones.Any(room => room is null || room.HabitacionId <= 0) ||
            input.Habitaciones.DistinctBy(room => room.HabitacionId).Count() != input.Habitaciones.Count)
            throw new ReglaException("Selecciona habitaciones válidas y sin duplicados.");
        var huespedes = input.Habitaciones.ToDictionary(room => room.HabitacionId,
            room => Name(room.Huesped, "el nombre del huésped", 120));
        var ids = huespedes.Keys.Order().ToArray();

        await using var connection = await database.OpenConnectionAsync(cancellation);
        await using var transaction = await connection.BeginTransactionAsync(cancellation);
        await LockSubmission(connection, transaction, input.Solicitud, cancellation);
        var existing = await ExistingReservation(connection, transaction, input.Solicitud, cancellation);
        if (existing is not null)
            return existing;

        await using (var check = Command(connection, transaction,
            "SELECT 1 FROM clientes WHERE id = @id", ("id", input.ClienteId)))
        {
            if (await check.ExecuteScalarAsync(cancellation) is null)
                throw new ReglaException("Cliente no existe.");
        }
        await using (var roomLocks = Command(connection, transaction,
            "SELECT id FROM habitaciones WHERE id = ANY(@ids) ORDER BY id FOR UPDATE", ("ids", ids)))
            await roomLocks.ExecuteNonQueryAsync(cancellation);
        await using var availability = Command(connection, transaction,
            Availability + "\nWHERE h.id = ANY(@ids)", ("ids", ids),
            ("llegada", input.Llegada), ("salida", input.Salida));
        var rooms = await ReadRooms(availability, cancellation);
        if (rooms.Count != ids.Length || rooms.Any(room => room.Estado != "Disponible"))
            throw new ReglaException("Una habitación seleccionada ya no está disponible. Consulta nuevamente.", 409);

        var subtotal = rooms.Sum(room => room.Tarifa * dias);
        var igv = Math.Round(subtotal * TasaIgv, 2, MidpointRounding.AwayFromZero);
        var total = subtotal + igv;
        await using var insert = Command(connection, transaction, """
            INSERT INTO reservas (solicitud, cliente_id, llegada, salida, subtotal, total)
            VALUES (@solicitud, @cliente, @llegada, @salida, @subtotal, @total) RETURNING numero
            """, ("solicitud", input.Solicitud), ("cliente", input.ClienteId), ("llegada", input.Llegada),
            ("salida", input.Salida), ("subtotal", subtotal), ("total", total));
        var numero = (int)(await insert.ExecuteScalarAsync(cancellation))!;
        foreach (var room in rooms)
        {
            await using var detail = Command(connection, transaction, """
                INSERT INTO reserva_detalles (reserva_numero, habitacion_id, huesped, tarifa)
                VALUES (@numero, @habitacion, @huesped, @tarifa)
                """, ("numero", numero), ("habitacion", room.Id), ("huesped", huespedes[room.Id]), ("tarifa", room.Tarifa));
            await detail.ExecuteNonQueryAsync(cancellation);
        }
        await transaction.CommitAsync(cancellation);
        return new(numero, dias, subtotal, igv, total);
    }

    private static async Task<ReservaGenerada?> ExistingReservation(NpgsqlConnection connection,
        NpgsqlTransaction transaction, Guid submission, CancellationToken cancellation)
    {
        await using var command = Command(connection, transaction, """
            SELECT numero, salida - llegada, subtotal, total - subtotal, total FROM reservas WHERE solicitud = @solicitud
            """, ("solicitud", submission));
        await using var row = await command.ExecuteReaderAsync(cancellation);
        return await row.ReadAsync(cancellation)
            ? new(row.GetInt32(0), row.GetInt32(1), row.GetDecimal(2), row.GetDecimal(3), row.GetDecimal(4))
            : null;
    }

    private static async Task<List<Habitacion>> ReadRooms(NpgsqlCommand command, CancellationToken cancellation)
    {
        await using var rows = await command.ExecuteReaderAsync(cancellation);
        var rooms = new List<Habitacion>();
        while (await rows.ReadAsync(cancellation))
            rooms.Add(new(rows.GetInt32(0), rows.GetString(1), rows.GetString(2), rows.GetDecimal(3), rows.GetString(4)));
        return rooms;
    }

    private static int Days(DateOnly llegada, DateOnly salida)
    {
        var days = salida.DayNumber - llegada.DayNumber;
        if (llegada == default || days is < 1 or > 365)
            throw new ReglaException("Ingresa una salida posterior a la llegada. La estadía máxima es de 365 noches.");
        return days;
    }

    private static string Name(string? value, string label, int limit)
    {
        value = value?.Trim();
        if (string.IsNullOrWhiteSpace(value) || value.Length > limit)
            throw new ReglaException($"Ingresa {label} (máximo {limit} caracteres).");
        return value;
    }
}
