using ColdRoom.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace ColdRoom.Api.Tests;

/// <summary>
/// What one test needs to run the real server: its own empty database and a clock it moves by hand.
/// The server can be started more than once, like a restart.
/// </summary>
public sealed class TestSite(DatabaseFixture databases) : IAsyncDisposable
{
    public static readonly DateTimeOffset Start = new(2026, 3, 1, 8, 0, 0, TimeSpan.Zero);

    private readonly List<WebApplicationFactory<Program>> _servers = [];

    public WatchedClock Clock { get; } = new(Start);

    public string ConnectionString { get; } = databases.NewDatabase();

    public WebApplicationFactory<Program> StartServer(
        string environment = "Development", params (string Key, string? Value)[] settings)
    {
        var server = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment(environment);
            builder.UseSetting("ConnectionStrings:Database", ConnectionString);
            foreach (var (key, value) in settings)
            {
                builder.UseSetting(key, value);
            }

            builder.ConfigureTestServices(services => services.AddSingleton<TimeProvider>(Clock));
        });
        _servers.Add(server);

        // The server starts here, so a start that fails is seen here.
        _ = server.Services;
        return server;
    }

    public AppDbContext Database() =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(ConnectionString).Options);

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
    }
}
