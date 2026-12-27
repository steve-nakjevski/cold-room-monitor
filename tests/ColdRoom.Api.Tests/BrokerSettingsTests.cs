using ColdRoom.Api.Receiving;
using Microsoft.Extensions.Configuration;

namespace ColdRoom.Api.Tests;

public sealed class BrokerSettingsTests
{
    private static readonly string Compose = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "compose.yaml"));

    [Fact]
    public void The_server_logs_in_at_the_broker_as_server_under_a_name_that_stays_the_same()
    {
        var broker = Settings("appsettings.json");

        Assert.Equal("server", broker.Username);
        Assert.Equal("coldroom-server", broker.ClientId);
    }

    [Fact]
    public void The_settings_point_at_the_broker_that_compose_starts()
    {
        var broker = Settings("appsettings.json");

        Assert.Equal("127.0.0.1", broker.Host);
        Assert.Contains($"\"127.0.0.1:${{BROKER_PORT:-{broker.Port}}}:1883\"", Compose);
    }

    [Fact]
    public void The_development_settings_hold_the_password_that_compose_gives_the_server()
    {
        var password = Settings("appsettings.Development.json").Password;

        Assert.NotEqual("", password);
        Assert.Contains($"SERVER_PASSWORD: {password}\n", Compose.ReplaceLineEndings("\n"));
    }

    [Fact]
    public void The_settings_that_ship_hold_no_broker_password()
    {
        Assert.Equal("", Shipped.Api("appsettings.json")["Broker:Password"]);
    }

    private static BrokerOptions Settings(string file) =>
        Shipped.Api(file).GetSection(BrokerOptions.SectionName).Get<BrokerOptions>() ?? new BrokerOptions();
}
