using System.Globalization;
using ColdRoom.Contracts;
using ColdRoom.Domain;
using ColdRoom.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using MQTTnet;
using Npgsql;

namespace ColdRoom.Api.Tests;

/// <summary>
/// What one test needs to run the real server: its own empty database, its own session at the
/// broker and a clock it moves by hand. The server can be started more than once, like a restart.
/// </summary>
public sealed class TestSite(DatabaseFixture databases, BrokerFixture broker) : IAsyncDisposable
{
    public static readonly DateTimeOffset Start = new(2026, 3, 1, 8, 0, 0, TimeSpan.Zero);

    private readonly List<WebApplicationFactory<Program>> _servers = [];
    private readonly string _clientId = $"test-server-{Guid.NewGuid():N}";

    public WatchedClock Clock { get; } = new(Start);

    public string ConnectionString { get; } = databases.NewDatabase();

    public LogCollector Logs { get; } = new();

    public TestPublisher Publisher { get; } = new(broker);

    /// <summary>Lets a test put its own part into the server before it starts.</summary>
    public Action<IServiceCollection> ReplaceServices { get; set; } = _ => { };

    public WebApplicationFactory<Program> StartServer(
        string environment = "Development", params (string Key, string? Value)[] settings)
    {
        var server = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment(environment);
            builder.UseSetting("ConnectionStrings:Database", ConnectionString);
            builder.UseSetting("Broker:Port", broker.Port.ToString(CultureInfo.InvariantCulture));
            builder.UseSetting("Broker:Password", BrokerFixture.ServerPassword);
            builder.UseSetting("Broker:ClientId", _clientId);
            builder.UseSetting("Logging:LogLevel:ColdRoom", "Debug");
            foreach (var (key, value) in settings)
            {
                builder.UseSetting(key, value);
            }

            builder.ConfigureLogging(logging => logging.ClearProviders().AddProvider(Logs));
            builder.ConfigureTestServices(services =>
            {
                services.AddSingleton<TimeProvider>(Clock);
                ReplaceServices(services);
            });
        });
        _servers.Add(server);

        // The server starts here, so a start that fails is seen here.
        _ = server.Services;
        return server;
    }

    /// <summary>The test reads through connections of its own, so the server gets no help with its own after an outage.</summary>
    public AppDbContext Database() => new(
        new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(new NpgsqlConnectionStringBuilder(ConnectionString) { Pooling = false }.ConnectionString)
            .Options);

    public async Task<bool> IsStoredAsync(ReadingMessage reading, CancellationToken cancellationToken)
    {
        await using var database = Database();
        return await database.Readings.AnyAsync(
            stored => stored.RoomId == reading.RoomId && stored.MeasuredAt == reading.MeasuredAt,
            cancellationToken);
    }

    public Task StoredAsync(ReadingMessage reading, CancellationToken cancellationToken) =>
        Poll.UntilAsync(() => IsStoredAsync(reading, cancellationToken), cancellationToken);

    public async Task<IReadOnlyList<Reading>> ReadingsAsync(CancellationToken cancellationToken)
    {
        await using var database = Database();
        return await database.Readings
            .OrderBy(reading => reading.MeasuredAt)
            .ThenBy(reading => reading.RoomId)
            .ToListAsync(cancellationToken);
    }

    public async Task<Room> RoomAsync(int id, CancellationToken cancellationToken)
    {
        await using var database = Database();
        return await database.Rooms.Include(room => room.Alarms).SingleAsync(room => room.Id == id, cancellationToken);
    }

    /// <summary>Puts a room into the state a test needs, with the rules of the room itself.</summary>
    public async Task ChangeRoomAsync(int id, Action<Room> change, CancellationToken cancellationToken)
    {
        await using var database = Database();
        var room = await database.Rooms.Include(room => room.Alarms).SingleAsync(room => room.Id == id, cancellationToken);
        change(room);
        await database.SaveChangesAsync(cancellationToken);
    }

    public async Task AddReadingsAsync(CancellationToken cancellationToken, params Reading[] readings)
    {
        await using var database = Database();
        database.Readings.AddRange(readings);
        await database.SaveChangesAsync(cancellationToken);
    }

    public async Task<bool> DatabaseExistsAsync(CancellationToken cancellationToken)
    {
        var name = new NpgsqlConnectionStringBuilder(ConnectionString).Database;
        var admin = new NpgsqlConnectionStringBuilder(ConnectionString) { Database = "postgres", Pooling = false };
        await using var connection = new NpgsqlConnection(admin.ConnectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = new NpgsqlCommand("SELECT count(*) FROM pg_database WHERE datname = @name", connection);
        command.Parameters.AddWithValue("name", name!);

        return (long)(await command.ExecuteScalarAsync(cancellationToken))! == 1;
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var server in _servers)
        {
            await server.DisposeAsync();
        }

        await Publisher.DisposeAsync();
        await EndSessionAsync();
    }

    /// <summary>Connects once more under the server's name with a clean start, so the broker drops the session.</summary>
    private async Task EndSessionAsync()
    {
        using var last = new MqttClientFactory().CreateMqttClient();
        await last.ConnectAsync(
            broker.Options("server", BrokerFixture.ServerPassword).WithClientId(_clientId).WithCleanStart().Build());
        await last.DisconnectAsync();
    }
}
