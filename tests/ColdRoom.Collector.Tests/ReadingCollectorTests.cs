using ColdRoom.Contracts;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace ColdRoom.Collector.Tests;

public sealed class ReadingCollectorTests : IDisposable
{
    private static readonly DateTimeOffset Start = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private readonly TempDatabase _database = new();
    private readonly FakeSensorReader _sensors = new();
    private readonly FakeTimeProvider _clock = new(Start);
    private readonly RecordingLogger<ReadingCollector> _logger = new();

    public void Dispose() => _database.Dispose();

    [Fact]
    public async Task One_round_saves_one_reading_for_each_sensor_with_the_time_of_the_round()
    {
        var collector = Collector(rooms: [1, 2, 3]);
        _clock.Advance(TimeSpan.FromSeconds(10));

        await collector.CollectAsync(Ct);

        Assert.Equal(
            [Reading(1, seconds: 10, 1.0m), Reading(2, seconds: 10, 2.0m), Reading(3, seconds: 10, 3.0m)],
            await Saved());
    }

    [Fact]
    public async Task Each_round_adds_its_own_readings()
    {
        var collector = Collector(rooms: [1, 2]);

        _clock.Advance(TimeSpan.FromSeconds(10));
        await collector.CollectAsync(Ct);
        _clock.Advance(TimeSpan.FromSeconds(10));
        await collector.CollectAsync(Ct);

        Assert.Equal(
            [Reading(1, 10, 1.0m), Reading(2, 10, 2.0m), Reading(1, 20, 1.0m), Reading(2, 20, 2.0m)],
            await Saved());
    }

    [Fact]
    public async Task The_measured_time_is_cut_to_whole_seconds()
    {
        var collector = Collector(rooms: [1]);
        _clock.Advance(TimeSpan.FromMilliseconds(10_734));

        await collector.CollectAsync(Ct);

        Assert.Equal([Reading(1, seconds: 10, 1.0m)], await Saved());
    }

    [Fact]
    public async Task A_temperature_is_rounded_to_one_decimal_place()
    {
        _sensors.Extra = 0.25m;
        var collector = Collector(rooms: [4]);

        await collector.CollectAsync(Ct);

        Assert.Equal([Reading(4, seconds: 0, 4.3m)], await Saved());
    }

    [Fact]
    public async Task A_sensor_that_fails_is_skipped_and_logged()
    {
        _sensors.BrokenRooms.Add(2);
        var collector = Collector(rooms: [1, 2, 3]);

        await collector.CollectAsync(Ct);

        Assert.Equal([Reading(1, 0, 1.0m), Reading(3, 0, 3.0m)], await Saved());
        var entry = Assert.Single(_logger.Entries);
        Assert.Equal(LogLevel.Warning, entry.Level);
        Assert.Contains("room 2", entry.Message);
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static ReadingMessage Reading(int roomId, int seconds, decimal temperature) =>
        new(roomId, Start.AddSeconds(seconds), temperature);

    private ReadingCollector Collector(int[] rooms)
    {
        var options = Options.Create(new CollectorOptions
        {
            DatabasePath = _database.Path,
            Sensors = [.. rooms.Select(room => new SensorOptions { RoomId = room })],
        });

        return new ReadingCollector(_sensors, _database.Outbox(), _clock, options, _logger);
    }

    private Task<IReadOnlyList<ReadingMessage>> Saved() => _database.Outbox().OldestAsync(100, Ct);
}
