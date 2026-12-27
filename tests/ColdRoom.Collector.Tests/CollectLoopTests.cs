using Microsoft.Extensions.Options;

namespace ColdRoom.Collector.Tests;

public sealed class CollectLoopTests : IDisposable
{
    private static readonly DateTimeOffset Start = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private readonly TempDatabase _database = new();
    private readonly WatchedClock _clock = new(Start);

    public void Dispose() => _database.Dispose();

    [Fact]
    public async Task Nothing_is_read_in_the_first_nine_seconds()
    {
        using var loop = Loop();
        await loop.StartAsync(Ct);
        await _clock.NextTimerAsync(Ct);

        _clock.Advance(TimeSpan.FromSeconds(9));
        await Task.Delay(200, Ct);

        Assert.Equal(0, await _database.Outbox().CountAsync(Ct));
        await loop.StopAsync(Ct);
    }

    [Fact]
    public async Task Twelve_sensors_give_12_readings_after_ten_seconds()
    {
        using var loop = Loop();
        await loop.StartAsync(Ct);
        await _clock.NextTimerAsync(Ct);

        _clock.Advance(TimeSpan.FromSeconds(10));

        await SavedAsync(12);
        var saved = await _database.Outbox().OldestAsync(100, Ct);
        Assert.Equal(Enumerable.Range(1, 12), saved.Select(reading => reading.RoomId));
        Assert.All(saved, reading => Assert.Equal(Start.AddSeconds(10), reading.MeasuredAt));
        await loop.StopAsync(Ct);
    }

    [Fact]
    public async Task A_round_runs_every_ten_seconds()
    {
        using var loop = Loop();
        await loop.StartAsync(Ct);
        await _clock.NextTimerAsync(Ct);

        _clock.Advance(TimeSpan.FromSeconds(10));
        await SavedAsync(12);
        _clock.Advance(TimeSpan.FromSeconds(10));
        await SavedAsync(24);
        _clock.Advance(TimeSpan.FromSeconds(10));
        await SavedAsync(36);

        var saved = await _database.Outbox().OldestAsync(100, Ct);
        Assert.Equal(
            [Start.AddSeconds(10), Start.AddSeconds(20), Start.AddSeconds(30)],
            saved.Select(reading => reading.MeasuredAt).Distinct());
        await loop.StopAsync(Ct);
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private CollectLoop Loop()
    {
        var options = Options.Create(new CollectorOptions
        {
            DatabasePath = _database.Path,
            Sensors = [.. Enumerable.Range(1, 12).Select(room => new SensorOptions { RoomId = room })],
        });
        var collector = new ReadingCollector(
            new FakeSensorReader(),
            _database.Outbox(),
            _clock,
            options,
            new RecordingLogger<ReadingCollector>());

        return new CollectLoop(collector, _clock, options);
    }

    private Task SavedAsync(int count) =>
        Wait.UntilAsync(async () => await _database.Outbox().CountAsync(Ct) == count, Ct);
}
