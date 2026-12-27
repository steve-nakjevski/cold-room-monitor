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

    private static CollectorOptions Shipped() => new ConfigurationBuilder()
        .AddJsonFile(Path.Combine(AppContext.BaseDirectory, "appsettings.json"))
        .Build()
        .GetSection(CollectorOptions.SectionName)
        .Get<CollectorOptions>()!;
}
