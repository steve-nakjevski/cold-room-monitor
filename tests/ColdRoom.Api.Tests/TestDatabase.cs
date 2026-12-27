using ColdRoom.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace ColdRoom.Api.Tests;

/// <summary>An empty database with the tables in it, for one test.</summary>
public sealed class TestDatabase
{
    private TestDatabase(string connectionString) => ConnectionString = connectionString;

    public string ConnectionString { get; }

    public static async Task<TestDatabase> CreateAsync(DatabaseFixture fixture, CancellationToken cancellationToken)
    {
        var database = new TestDatabase(fixture.NewDatabase());
        await using var context = database.Context();
        await context.Database.MigrateAsync(cancellationToken);
        return database;
    }

    public AppDbContext Context(params IInterceptor[] interceptors) => new(Options(interceptors));

    public GatedDbContext GatedContext() => new(Options());

    private DbContextOptions<AppDbContext> Options(params IInterceptor[] interceptors) =>
        new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(ConnectionString)
            .AddInterceptors(interceptors)
            .Options;
}
