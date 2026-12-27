using Npgsql;
using Testcontainers.PostgreSql;

namespace ColdRoom.Api.Tests;

/// <summary>
/// PostgreSQL in Docker, the image compose.yaml uses. Every test gets a database of its own in it.
/// The port on this machine is fixed, so the address stays the same when a test stops and starts PostgreSQL.
/// </summary>
public sealed class DatabaseFixture : IAsyncLifetime
{
    public const string Image = "postgres:18.7-alpine";

    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder(Image)
        .WithPortBinding(BrokerFixture.FreePort(), 5432)
        .Build();

    public async ValueTask InitializeAsync() => await _container.StartAsync();

    public async ValueTask DisposeAsync() => await _container.DisposeAsync();

    public Task StopAsync(CancellationToken cancellationToken) => _container.StopAsync(cancellationToken);

    public Task StartAsync(CancellationToken cancellationToken) => _container.StartAsync(cancellationToken);

    public string NewDatabase() =>
        new NpgsqlConnectionStringBuilder(_container.GetConnectionString())
        {
            Database = $"test_{Guid.NewGuid():N}",
        }.ConnectionString;
}
