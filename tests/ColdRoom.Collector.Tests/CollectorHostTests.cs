using System.Globalization;
using ColdRoom.Collector.Sensors;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ColdRoom.Collector.Tests;

[Collection(BrokerCollection.Name)]
public sealed class CollectorHostTests(BrokerFixture broker) : IDisposable
{
    private static readonly DateTimeOffset Start = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private readonly TempDatabase _database = new();
    private readonly WatchedClock _clock = new(Start);

    public void Dispose() => _database.Dispose();

    [Fact]
    public async Task The_running_collector_sends_a_reading_of_each_of_the_12_rooms_after_ten_seconds()
    {
        using var subscriber = await TestSubscriber.StartAsync(broker, Ct);
        using var host = Host();
        await host.StartAsync(Ct);

        // The collect loop and the send loop each set a timer. Then the clock can move.
        await _clock.NextTimerAsync(Ct);
        await _clock.NextTimerAsync(Ct);
        _clock.Advance(TimeSpan.FromSeconds(10));
        await Poll.UntilAsync(
            async () => subscriber.Received.Count >= 12 || await _database.Outbox().CountAsync(Ct) >= 12,
            Ct);
        await Poll.UntilAsync(
            () =>
            {
                _clock.Advance(TimeSpan.FromMilliseconds(100));
                return Task.FromResult(subscriber.Received.Count >= 12);
            },
            Ct);

        var first = subscriber.Received.Take(12).ToList();
        Assert.Equal(Enumerable.Range(1, 12), first.Select(reading => reading.RoomId));
        Assert.All(first, reading => Assert.Equal(Start.AddSeconds(10), reading.MeasuredAt));
        Assert.InRange(first[11].Temperature, -25.0m, -23.0m);
        await host.StopAsync(Ct);
    }

    [Fact]
    public async Task A_room_set_as_warm_in_the_settings_reads_warm_without_a_restart()
    {
        using var host = Host();
        using var normal = Host();
        var sensors = host.Services.GetRequiredService<ISensorReader>();
        var settings = (IConfigurationRoot)host.Services.GetRequiredService<IConfiguration>();

        settings["Collector:WarmRoomId"] = "4";
        settings.Reload();

        var expected = await normal.Services.GetRequiredService<ISensorReader>().ReadAsync(4, Ct);
        await Poll.UntilAsync(
            () => Task.FromResult(host.Services.GetRequiredService<IOptionsMonitor<CollectorOptions>>().CurrentValue.WarmRoomId == 4),
            Ct);
        Assert.Equal(expected + 8.0m, await sensors.ReadAsync(4, Ct));
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>The collector as Program.cs builds it, with the settings that ship, the test broker and a clock the test moves.</summary>
    private IHost Host()
    {
        var builder = Microsoft.Extensions.Hosting.Host.CreateApplicationBuilder();
        builder.Logging.ClearProviders();
        builder.Configuration.AddJsonFile(Path.Combine(AppContext.BaseDirectory, "appsettings.json"));
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Collector:DatabasePath"] = _database.Path,
            ["Collector:Broker:Port"] = broker.Port.ToString(CultureInfo.InvariantCulture),
            ["Collector:Broker:Password"] = BrokerFixture.CollectorPassword,
        });
        builder.Services.AddSingleton<TimeProvider>(_clock);
        builder.Services.AddCollector(builder.Configuration);

        return builder.Build();
    }
}
