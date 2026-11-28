using HotelTaller.Models;
using Npgsql;
using static HotelTaller.Data.Database;

namespace HotelTaller.Data;

public sealed class TallerRepository(NpgsqlDataSource database)
{
    public async Task<List<Material>> Catalog(CancellationToken cancellation)
    {
        await using var connection = await database.OpenConnectionAsync(cancellation);
        await using var command = Command(connection, null, "SELECT id, codigo, nombre, marca FROM materiales ORDER BY codigo");
        await using var rows = await command.ExecuteReaderAsync(cancellation);
        var materials = new List<Material>();
        while (await rows.ReadAsync(cancellation))
            materials.Add(new(rows.GetInt32(0), rows.GetString(1), rows.GetString(2), rows.GetString(3)));
        return materials;
    }

    public async Task<RequerimientoGenerado> Save(string operario, NuevoRequerimiento input,
        CancellationToken cancellation)
    {
        if (input.Solicitud == Guid.Empty || input.Materiales is not { Count: > 0 and <= 100 })
            throw new ReglaException("Agrega por lo menos un material y como máximo 100.");
        if (input.Materiales.Any(material => material is null || material.MaterialId <= 0 || material.Cantidad is < 1 or > 9999) ||
            input.Materiales.DistinctBy(material => material.MaterialId).Count() != input.Materiales.Count)
            throw new ReglaException("Selecciona materiales sin duplicados y cantidades enteras de 1 a 9999.");
        var ids = input.Materiales.Select(material => material.MaterialId).ToArray();

        await using var connection = await database.OpenConnectionAsync(cancellation);
        await using var transaction = await connection.BeginTransactionAsync(cancellation);
        await LockSubmission(connection, transaction, input.Solicitud, cancellation);
        await using var find = Command(connection, transaction, """
            SELECT numero, operario_codigo FROM requerimientos WHERE solicitud = @solicitud
            """, ("solicitud", input.Solicitud));
        await using (var row = await find.ExecuteReaderAsync(cancellation))
        {
            if (await row.ReadAsync(cancellation))
            {
                if (row.GetString(1) != operario)
                    throw new ReglaException("El requerimiento pertenece a otro operario.", 409);
                return new(row.GetInt32(0));
            }
        }
        await using var check = Command(connection, transaction,
            "SELECT count(*) FROM materiales WHERE id = ANY(@ids)", ("ids", ids));
        if ((long)(await check.ExecuteScalarAsync(cancellation))! != ids.Length)
            throw new ReglaException("Uno de los materiales ya no está registrado. Consulta nuevamente.", 409);
        await using var insert = Command(connection, transaction, """
            INSERT INTO requerimientos (solicitud, operario_codigo)
            VALUES (@solicitud, @operario) RETURNING numero
            """, ("solicitud", input.Solicitud), ("operario", operario));
        var numero = (int)(await insert.ExecuteScalarAsync(cancellation))!;
        foreach (var line in input.Materiales)
        {
            await using var detail = Command(connection, transaction, """
                INSERT INTO requerimiento_detalles (requerimiento_numero, material_id, cantidad)
                VALUES (@numero, @material, @cantidad)
                """, ("numero", numero), ("material", line.MaterialId), ("cantidad", line.Cantidad));
            await detail.ExecuteNonQueryAsync(cancellation);
        }
        await transaction.CommitAsync(cancellation);
        return new(numero);
    }
}
