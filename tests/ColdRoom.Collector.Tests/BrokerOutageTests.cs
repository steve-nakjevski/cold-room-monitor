using ColdRoom.Collector.Sending;
using ColdRoom.Contracts;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace ColdRoom.Collector.Tests;

[Collection(BrokerCollection.Name)]
public sealed class BrokerOutageTests(BrokerFixture broker) : IDisposable
{
    private static readonly DateTimeOffset Start = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private readonly TempDatabase _database = new();
    private readonly FakeTimeProvider _clock = new(Start);

    public void Dispose() => _database.Dispose();

    [Fact]
    public async Task Readings_taken_while_the_broker_was_stopped_arrive_once_and_in_order()
    {
        var options = TestSending.Options(broker, _database);
        options.Sensors = [.. Enumerable.Range(1, 12).Select(room => new SensorOptions { RoomId = room })];
        var collector = new ReadingCollector(
            new FakeSensorReader(),
            _database.Outbox(),
            _clock,
            Options.Create(options),
            new RecordingLogger<ReadingCollector>());
        using var sender = Sender(options);

        IReadOnlyList<ReadingMessage> before;
        using (var early = await TestSubscriber.StartAsync(broker, Ct))
        {
            for (var round = 0; round < 3; round++)
            {
                await RoundAsync(collector);
                await sender.SendAllAsync(Ct);
            }

            await early.CountAsync(36, Ct);
            before = early.Received;
        }

        SendResult whileStopped;
        await broker.StopAsync(Ct);
        try
        {
            // Five minutes without a broker.
            for (var round = 0; round < 30; round++)
            {
                await RoundAsync(collector);
            }

            whileStopped = await sender.SendPendingAsync(Ct);
        }
        finally
        {
            await broker.StartAsync(Ct);
        }

        using var late = await TestSubscriber.StartAsync(broker, Ct);
        var firstStep = await sender.SendPendingAsync(Ct);
        await RoundAsync(collector);
        await sender.SendAllAsync(Ct);

        Assert.Equal(new SendResult(Sent: 0, Failed: true), whileStopped);
        Assert.Equal(new SendResult(Sent: 100, Failed: false), firstStep);
        await late.CountAsync(372, Ct);
        ReadingMessage[] arrived = [.. before, .. late.Received];
        Assert.Equal(Rounds(34, rooms: 12), arrived);
        Assert.Equal(0, await _database.Outbox().CountAsync(Ct));
    }

    [Fact]
    public async Task The_broker_keeps_2000_readings_for_a_reader_that_is_away_and_over_its_own_restart()
    {
        var saved = Rounds(200, rooms: 10);
        using var reader = await TestSubscriber.StartAsync(broker, Ct, session: $"server-{Guid.NewGuid():N}");
        try
        {
            await reader.LeaveAsync(Ct);

            await _database.Outbox().AddAsync(saved, Ct);
            using var sender = Sender(TestSending.Options(broker, _database));
            await sender.SendAllAsync(Ct);
            await broker.StopAsync(Ct);
            await broker.StartAsync(Ct);
            await reader.ReturnAsync(Ct);

            await reader.CountAsync(2000, Ct);
            Assert.Equal(saved, reader.Received);
        }
        finally
        {
            await reader.EndSessionAsync(Ct);
        }
    }

    [Fact]
    public async Task Readings_sent_before_any_reader_subscribed_wait_and_arrive_in_order()
    {
        var saved = Rounds(3, rooms: 10);
        await _database.Outbox().AddAsync(saved, Ct);
        using var sender = Sender(TestSending.Options(broker, _database));

        var early = await sender.SendPendingAsync(Ct);
        var kept = await _database.Outbox().CountAsync(Ct);
        using var reader = await TestSubscriber.StartAsync(broker, Ct, session: $"server-{Guid.NewGuid():N}");
        try
        {
            await sender.SendAllAsync(Ct);

            Assert.Equal(new SendResult(Sent: 0, Failed: true), early);
            Assert.Equal(30, kept);
            await reader.CountAsync(30, Ct);
            Assert.Equal(saved, reader.Received);
            Assert.Equal(0, await _database.Outbox().CountAsync(Ct));
        }
        finally
        {
            await reader.EndSessionAsync(Ct);
        }
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>The readings of the first rounds in measured order. The fake sensor reads the room number.</summary>
    private static ReadingMessage[] Rounds(int count, int rooms) =>
    [
        .. from round in Enumerable.Range(1, count)
           from room in Enumerable.Range(1, rooms)
           select new ReadingMessage(room, Start.AddSeconds(10 * round), room),
    ];

    private async Task RoundAsync(ReadingCollector collector)
    {
        _clock.Advance(TimeSpan.FromSeconds(10));
        await collector.CollectAsync(Ct);
    }

    private ReadingSender Sender(CollectorOptions options) =>
        new(_database.Outbox(), Options.Create(options), new RecordingLogger<ReadingSender>());
}
