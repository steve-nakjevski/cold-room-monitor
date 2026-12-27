using ColdRoom.Infrastructure;
using ColdRoom.Infrastructure.Seeding;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ColdRoom.Api.Tests;

[Collection(ServerCollection.Name)]
public sealed class SeedingTests(DatabaseFixture databases, BrokerFixture broker)
{
    [Fact]
    public async Task A_development_server_creates_the_tables_and_the_12_rooms()
    {
        await using var site = new TestSite(databases, broker);

        site.StartServer();

        await using var database = site.Database();
        var rooms = await database.Rooms.OrderBy(room => room.Id).ToListAsync(Ct);
        Assert.Equal(
            SeedData.Rooms,
            rooms.Select(room => new SeedRoom(room.Id, room.Name, room.LowestAllowed, room.HighestAllowed)));
        Assert.All(rooms, room => Assert.Equal(TestSite.Start, room.CreatedAt));
        Assert.All(rooms, room => Assert.Null(room.CurrentTemperature));
    }

    [Fact]
    public async Task A_development_server_creates_the_demo_users_with_the_demo_password()
    {
        await using var site = new TestSite(databases, broker);

        var server = site.StartServer();

        await using var scope = server.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
        Assert.Equal(2, SeedData.UserEmails.Count);
        Assert.Equal(SeedData.UserEmails.Order(), (await users.Users.ToListAsync(Ct)).Select(user => user.Email).Order());
        foreach (var email in SeedData.UserEmails)
        {
            var user = await users.FindByNameAsync(email);
            Assert.NotNull(user);
            Assert.True(await users.CheckPasswordAsync(user, SeedData.DemoPassword));
            Assert.True(user.LockoutEnabled);
        }
    }

    [Fact]
    public void The_demo_users_have_invented_addresses()
    {
        Assert.All(SeedData.UserEmails, email => Assert.EndsWith("@example.com", email));
    }

    [Fact]
    public async Task A_restart_keeps_the_rooms_and_users_as_they_are()
    {
        await using var site = new TestSite(databases, broker);
        await site.StartServer().DisposeAsync();
        string[] hashes;
        await using (var database = site.Database())
        {
            hashes = await PasswordHashesAsync(database);
        }

        site.Clock.Advance(TimeSpan.FromHours(1));
        site.StartServer();

        await using var after = site.Database();
        var rooms = await after.Rooms.ToListAsync(Ct);
        Assert.Equal(12, rooms.Count);
        Assert.All(rooms, room => Assert.Equal(TestSite.Start, room.CreatedAt));
        Assert.Equal(hashes, await PasswordHashesAsync(after));
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("Staging")]
    public async Task The_server_refuses_to_start_when_seeding_is_on_outside_Development_and_Demo(string environment)
    {
        await using var site = new TestSite(databases, broker);

        var refused = Assert.ThrowsAny<Exception>(() => site.StartServer(environment, (DatabaseSetup.SeedSetting, "true")));

        Assert.IsType<InvalidOperationException>(refused);
        Assert.Contains("only allowed in Development and Demo", refused.Message);
        Assert.False(await site.DatabaseExistsAsync(Ct));
    }

    [Fact]
    public async Task The_Demo_environment_seeds_when_the_setting_is_on()
    {
        await using var site = new TestSite(databases, broker);

        site.StartServer("Demo", (DatabaseSetup.SeedSetting, "true"));

        await using var database = site.Database();
        Assert.Equal(12, await database.Rooms.CountAsync(Ct));
        Assert.Equal(2, await database.Users.CountAsync(Ct));
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("Demo")]
    public async Task Without_the_setting_the_tables_are_created_and_nothing_is_seeded(string environment)
    {
        await using var site = new TestSite(databases, broker);

        site.StartServer(environment);

        await using var database = site.Database();
        Assert.Equal(0, await database.Rooms.CountAsync(Ct));
        Assert.Equal(0, await database.Users.CountAsync(Ct));
    }

    [Fact]
    public void Seeding_is_on_only_in_the_development_settings()
    {
        Assert.Equal("False", Shipped.Api("appsettings.json")[DatabaseSetup.SeedSetting]);
        Assert.Equal("True", Shipped.Api("appsettings.Development.json")[DatabaseSetup.SeedSetting]);
    }

    [Fact]
    public void The_development_settings_open_the_database_that_compose_starts()
    {
        var compose = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "compose.yaml"));
        var connection = new Npgsql.NpgsqlConnectionStringBuilder(
            Shipped.Api("appsettings.Development.json")["ConnectionStrings:Database"]);

        Assert.Equal("127.0.0.1", connection.Host);
        Assert.Contains($"\"127.0.0.1:${{DATABASE_PORT:-{connection.Port}}}:5432\"", compose);
        Assert.Contains($"POSTGRES_USER: {connection.Username}", compose);
        Assert.Contains($"POSTGRES_PASSWORD: {connection.Password}", compose);
        Assert.Contains($"POSTGRES_DB: {connection.Database}", compose);
    }

    [Fact]
    public void The_settings_that_ship_hold_no_database_password()
    {
        Assert.True(string.IsNullOrEmpty(Shipped.Api("appsettings.json")["ConnectionStrings:Database"]));
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static Task<string[]> PasswordHashesAsync(AppDbContext database) =>
        database.Users.OrderBy(user => user.Email).Select(user => user.PasswordHash!).ToArrayAsync(Ct);
}
