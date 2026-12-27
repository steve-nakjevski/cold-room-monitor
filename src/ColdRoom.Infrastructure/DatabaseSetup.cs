using ColdRoom.Infrastructure.Seeding;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace ColdRoom.Infrastructure;

public static class DatabaseSetup
{
    public const string SeedSetting = "Database:Seed";

    /// <summary>Creates or updates the tables, and adds the demo data when the setting asks for it.</summary>
    public static async Task PrepareDatabaseAsync(this IServiceProvider services, CancellationToken cancellationToken)
    {
        var seed = services.GetRequiredService<IConfiguration>().GetValue<bool>(SeedSetting);
        var environment = services.GetRequiredService<IHostEnvironment>();

        // Checked before anything touches the database: the demo users have a password everybody knows.
        if (seed && !environment.IsDevelopment() && !environment.IsEnvironment("Demo"))
        {
            throw new InvalidOperationException(
                $"Seeding is only allowed in Development and Demo, and this is {environment.EnvironmentName}. " +
                $"Switch {SeedSetting} off.");
        }

        await using var scope = services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.MigrateAsync(cancellationToken);

        if (seed)
        {
            await scope.ServiceProvider.GetRequiredService<Seeder>().SeedAsync(cancellationToken);
        }
    }
}
