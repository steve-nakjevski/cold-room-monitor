using System.Globalization;
using ColdRoom.Contracts;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Options;

namespace ColdRoom.Collector.Storage;

/// <summary>
/// The readings that wait to be sent, in a SQLite file.
/// Every reading goes in here first and leaves only after the broker accepted it.
/// </summary>
public sealed class Outbox
{
    // Times are stored as UTC text of a fixed width, so sorting the text sorts by time.
    private const string CreateTable = """
        CREATE TABLE IF NOT EXISTS readings (
            measured_at TEXT NOT NULL,
            room_id INTEGER NOT NULL,
            temperature TEXT NOT NULL,
            PRIMARY KEY (measured_at, room_id)
        ) WITHOUT ROWID
        """;

    private readonly string _connectionString;

    public Outbox(IOptions<CollectorOptions> options)
    {
        // A Windows service starts in the system folder, so a relative path counts from the program's folder.
        var path = Path.GetFullPath(options.Value.DatabasePath, AppContext.BaseDirectory);
        _connectionString = new SqliteConnectionStringBuilder { DataSource = path }.ToString();
    }

    public async Task AddAsync(IReadOnlyCollection<ReadingMessage> readings, CancellationToken cancellationToken)
    {
        await using var connection = await OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        foreach (var reading in readings)
        {
            await using var command = connection.CreateCommand();
            command.CommandText = """
                INSERT OR IGNORE INTO readings (measured_at, room_id, temperature)
                VALUES ($measuredAt, $roomId, $temperature)
                """;
            command.Parameters.AddWithValue("$measuredAt", Text(reading.MeasuredAt));
            command.Parameters.AddWithValue("$roomId", reading.RoomId);
            command.Parameters.AddWithValue("$temperature", reading.Temperature.ToString(CultureInfo.InvariantCulture));
            await command.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<ReadingMessage>> OldestAsync(int count, CancellationToken cancellationToken)
    {
        await using var connection = await OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT measured_at, room_id, temperature
            FROM readings
            ORDER BY measured_at, room_id
            LIMIT $count
            """;
        command.Parameters.AddWithValue("$count", count);

        var readings = new List<ReadingMessage>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            readings.Add(new ReadingMessage(
                reader.GetInt32(1),
                DateTimeOffset.Parse(reader.GetString(0), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind),
                decimal.Parse(reader.GetString(2), CultureInfo.InvariantCulture)));
        }

        return readings;
    }

    public async Task RemoveAsync(IReadOnlyCollection<ReadingMessage> readings, CancellationToken cancellationToken)
    {
        await using var connection = await OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        foreach (var reading in readings)
        {
            await using var command = connection.CreateCommand();
            command.CommandText = "DELETE FROM readings WHERE measured_at = $measuredAt AND room_id = $roomId";
            command.Parameters.AddWithValue("$measuredAt", Text(reading.MeasuredAt));
            command.Parameters.AddWithValue("$roomId", reading.RoomId);
            await command.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
    }

    public async Task<int> CountAsync(CancellationToken cancellationToken)
    {
        await using var connection = await OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM readings";

        return Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken), CultureInfo.InvariantCulture);
    }

    private static string Text(DateTimeOffset time) => time.UtcDateTime.ToString("O", CultureInfo.InvariantCulture);

    private async Task<SqliteConnection> OpenAsync(CancellationToken cancellationToken)
    {
        var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = CreateTable;
        await command.ExecuteNonQueryAsync(cancellationToken);

        return connection;
    }
}
