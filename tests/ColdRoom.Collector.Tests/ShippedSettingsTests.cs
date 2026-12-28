using Microsoft.Extensions.Configuration;

namespace ColdRoom.Collector.Tests;

public sealed class ShippedSettingsTests
{
    [Fact]
    public void There_is_a_sensor_for_each_of_the_12_rooms()
    {
        var options = Shipped();

        Assert.Equal(Enumerable.Range(1, 12), options.Sensors.Select(sensor => sensor.RoomId));
    }

    [Fact]
    public void Chilled_rooms_and_freezers_are_both_there()
    {
        var options = Shipped();

        Assert.Contains(options.Sensors, sensor => sensor.Around > 0);
        Assert.Contains(options.Sensors, sensor => sensor.Around == -19.5m);
    }

    [Fact]
    public void No_room_is_warm_in_the_settings_that_ship()
    {
        var settings = Settings("appsettings.json");

        Assert.Contains(settings.GetSection("Collector").GetChildren(), setting => setting.Key == "WarmRoomId");
        Assert.Null(Shipped().WarmRoomId);
        Assert.Equal(8.0m, Shipped().WarmBy);
    }

    /// <summary>compose.yaml always passes the setting on, and it is empty when nobody asks for a warm room.</summary>
    [Theory]
    [InlineData("", null)]
    [InlineData("4", 4)]
    public void An_empty_warm_room_means_no_warm_room(string value, int? room)
    {
        var settings = new ConfigurationBuilder()
            .AddInMemoryCollection([new("Collector:WarmRoomId", value)])
            .Build();

        Assert.Equal(room, settings.GetSection(CollectorOptions.SectionName).Get<CollectorOptions>()!.WarmRoomId);
    }

    [Fact]
    public void The_settings_that_ship_name_the_broker_login_without_its_password()
    {
        var settings = Settings("appsettings.json");

        Assert.Equal("collector", settings["Collector:Broker:Username"]);
        Assert.True(string.IsNullOrEmpty(settings["Collector:Broker:Password"]));
    }

    [Fact]
    public void The_development_settings_hold_the_password_compose_gives_the_collector()
    {
        var password = Settings("appsettings.Development.json")["Collector:Broker:Password"];
        var compose = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "compose.yaml"));

        Assert.False(string.IsNullOrEmpty(password));
        Assert.Contains($"COLLECTOR_PASSWORD: {password}", compose);
    }

    private static CollectorOptions Shipped() => Settings("appsettings.json")
        .GetSection(CollectorOptions.SectionName)
        .Get<CollectorOptions>()!;

    private static IConfigurationRoot Settings(string file) => new ConfigurationBuilder()
        .AddJsonFile(Path.Combine(AppContext.BaseDirectory, file))
        .Build();
}
