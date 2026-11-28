using Npgsql;

namespace HotelTaller.Data;

public static class Database
{
    public static async Task Initialize(NpgsqlDataSource dataSource)
    {
        const string schema = "HotelTaller.Sql.schema.sql";
        using var stream = typeof(Database).Assembly.GetManifestResourceStream(schema)
            ?? throw new InvalidOperationException("Falta el esquema SQL.");
        using var reader = new StreamReader(stream);
        await using var connection = await dataSource.OpenConnectionAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        await using (var @lock = new NpgsqlCommand("SELECT pg_advisory_xact_lock(24006201)", connection, transaction))
            await @lock.ExecuteNonQueryAsync();
        await using var command = new NpgsqlCommand(await reader.ReadToEndAsync(), connection, transaction);
        await command.ExecuteNonQueryAsync();
        await transaction.CommitAsync();
    }

    internal static NpgsqlCommand Command(NpgsqlConnection connection, NpgsqlTransaction? transaction,
        string sql, params (string Key, object Value)[] parameters)
    {
        var command = new NpgsqlCommand(sql, connection, transaction);
        foreach (var (key, value) in parameters)
            command.Parameters.AddWithValue(key, value);
        return command;
    }

    internal static async Task LockSubmission(NpgsqlConnection connection, NpgsqlTransaction transaction,
        Guid submission, CancellationToken cancellation)
    {
        await using var command = Command(connection, transaction,
            "SELECT pg_advisory_xact_lock(hashtextextended(@solicitud, 0))", ("solicitud", submission.ToString()));
        await command.ExecuteNonQueryAsync(cancellation);
    }
}
