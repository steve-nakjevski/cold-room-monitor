using System.Text.Json;
using ColdRoom.Api.Receiving;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace ColdRoom.Api.Tests;

/// <summary>
/// The collector, the broker, the server and the database together, on one clock.
/// A round is 10 seconds: the collector reads its 12 simulated sensors and sends, and the server stores.
/// The result is read the way the web app reads it.
/// </summary>
[Collection(ServerCollection.Name)]
public sealed class EndToEndTests : IAsyncDisposable
{
    // The seeded room 4, Fish, allows -1.0 to 3.0. Its sensor reads around 1.0, and around 9.0 when it is the warm room.
    private const int Fish = 4;
    private const int Rooms = 12;

    private static readonly TimeSpan Round = TimeSpan.FromSeconds(10);

    private readonly TestSite _site;
    private readonly TestCollector _collector;
    private int _collected;

    public EndToEndTests(DatabaseFixture databases, BrokerFixture broker)
    {
        _site = new TestSite(databases, broker);
        _collector = new TestCollector(broker, _site.Clock);
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask DisposeAsync()
    {
        _collector.Dispose();
        await _site.DisposeAsync();
    }

    [Fact]
    public async Task In_a_normal_run_of_15_minutes_every_reading_is_stored_and_no_room_gets_an_alarm()
    {
        using var browser = await StartServerAsync();

        await RunAsync(rounds: 90);

        Assert.Equal(90 * Rooms, await StoredCountAsync());
        Assert.Empty(await AlarmsAsync(browser));
        Assert.Equal(Enumerable.Repeat("normal", Rooms), await StatesAsync(browser));
    }

    [Fact]
    public async Task A_room_that_is_warm_for_10_minutes_gets_one_alarm_and_it_ends_with_the_first_normal_reading()
    {
        using var browser = await StartServerAsync();
        await _collector.MakeWarmAsync(Fish, Ct);

        // The first warm reading is measured at 08:00:10. After 60 rounds the room is warm for 9 minutes 50.
        await RunAsync(rounds: 60);
        Assert.Empty(await AlarmsAsync(browser));
        Assert.Equal("outsideLimits", (await StatesAsync(browser))[Fish - 1]);

        await RunAsync(rounds: 1);
        var alarm = new SeenAlarm(Fish, "temperature", TestSite.Start.AddMinutes(10).AddSeconds(10), EndedAt: null);
        Assert.Equal([alarm], await AlarmsAsync(browser));
        Assert.Equal("alarm", (await StatesAsync(browser))[Fish - 1]);

        // Five more warm minutes: it stays the one alarm.
        await RunAsync(rounds: 30);
        Assert.Equal([alarm], await AlarmsAsync(browser));

        await _collector.MakeWarmAsync(null, Ct);
        await RunAsync(rounds: 1);
        Assert.Equal([alarm with { EndedAt = _site.Clock.GetUtcNow() }], await AlarmsAsync(browser));
        Assert.Equal(Enumerable.Repeat("normal", Rooms), await StatesAsync(browser));
    }

    [Fact]
    public async Task A_room_that_is_warm_for_9_minutes_50_gets_no_alarm()
    {
        using var browser = await StartServerAsync();
        await _collector.MakeWarmAsync(Fish, Ct);
        await RunAsync(rounds: 60);
        Assert.Equal("outsideLimits", (await StatesAsync(browser))[Fish - 1]);

        await _collector.MakeWarmAsync(null, Ct);
        await RunAsync(rounds: 6);

        Assert.Empty(await AlarmsAsync(browser));
        Assert.Equal(Enumerable.Repeat("normal", Rooms), await StatesAsync(browser));
    }

    [Fact]
    public async Task Readings_collected_before_the_server_first_started_are_stored_after_it_starts()
    {
        await CollectAsync(rounds: 3);

        // Nobody reads at the broker yet, so the collector keeps what it has.
        var first = await _collector.TrySendAsync(Ct);
        Assert.Equal((0, true), (first.Sent, first.Failed));
        var waiting = await _collector.WaitingAsync(Ct);
        Assert.Equal(3 * Rooms, waiting.Count);

        using var browser = await StartServerAsync();
        await _collector.SendAllAsync(Ct);
        await StoredAsync(3 * Rooms);

        Assert.Equal(
            waiting.Select(reading => (reading.MeasuredAt, reading.RoomId, reading.Temperature)),
            (await _site.ReadingsAsync(Ct)).Select(reading => (reading.MeasuredAt, reading.RoomId, reading.Temperature)));
        Assert.Equal(Enumerable.Repeat("normal", Rooms), await StatesAsync(browser));
    }

    [Fact]
    public async Task Readings_the_collector_sends_a_second_time_are_stored_once()
    {
        using var browser = await StartServerAsync();
        await CollectAsync(rounds: 9);
        var readings = await _collector.WaitingAsync(Ct);
        await _collector.SendAllAsync(Ct);
        await StoredAsync(9 * Rooms);

        await _collector.PutBackAsync(readings, Ct);
        await _collector.SendAllAsync(Ct);

        // A fresh round behind them: when it is stored, the server has seen all 108 a second time.
        await RunAsync(rounds: 1);
        Assert.Equal(108, readings.Count);
        Assert.Equal(108 + Rooms, await StoredCountAsync());
        Assert.Empty(_site.Logs.Of<ReadingReceiver>(LogLevel.Warning));
        Assert.Empty(await AlarmsAsync(browser));
    }

    private async Task<Browser> StartServerAsync()
    {
        var browser = new Browser(_site.StartServer());
        await browser.LogInAsync(Ct);
        return browser;
    }

    /// <summary>Every round the clock moves 10 seconds and the collector reads its sensors. Nothing is sent.</summary>
    private async Task CollectAsync(int rounds)
    {
        for (var round = 0; round < rounds; round++)
        {
            _site.Clock.Advance(Round);
            await _collector.CollectAsync(Ct);
            _collected += Rooms;
        }
    }

    /// <summary>Every round the collector reads and sends, and the test waits until the server stored it.</summary>
    private async Task RunAsync(int rounds)
    {
        for (var round = 0; round < rounds; round++)
        {
            await CollectAsync(rounds: 1);
            await _collector.SendAllAsync(Ct);
            await StoredAsync(_collected);
        }
    }

    private Task StoredAsync(int count) => Poll.UntilAsync(async () => await StoredCountAsync() == count, Ct);

    private async Task<int> StoredCountAsync()
    {
        await using var database = _site.Database();
        return await database.Readings.CountAsync(Ct);
    }

    /// <summary>The alarms that need attention, as the web app gets them.</summary>
    private static async Task<List<SeenAlarm>> AlarmsAsync(Browser browser)
    {
        var alarms = await browser.GetJsonAsync("/api/alarms", Ct);

        return
        [
            .. alarms.EnumerateArray().Select(alarm => new SeenAlarm(
                alarm.GetProperty("roomId").GetInt32(),
                alarm.GetProperty("type").GetString()!,
                alarm.GetProperty("startedAt").GetDateTimeOffset(),
                alarm.GetProperty("endedAt").ValueKind == JsonValueKind.Null
                    ? null
                    : alarm.GetProperty("endedAt").GetDateTimeOffset())),
        ];
    }

    /// <summary>The state of each room in the overview, room 1 first.</summary>
    private static async Task<List<string>> StatesAsync(Browser browser)
    {
        var rooms = await browser.GetJsonAsync("/api/rooms", Ct);

        return [.. rooms.EnumerateArray().Select(room => room.GetProperty("state").GetString()!)];
    }

    private sealed record SeenAlarm(int RoomId, string Type, DateTimeOffset StartedAt, DateTimeOffset? EndedAt);
}
