using ColdRoom.Collector.Sending;
using ColdRoom.Contracts;
using Microsoft.Extensions.Options;

namespace ColdRoom.Collector.Tests;

[Collection(BrokerCollection.Name)]
public sealed class SendLoopTests(BrokerFixture broker) : IDisposable
{
    private static readonly DateTimeOffset Start = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private readonly TempDatabase _database = new();
    private readonly WatchedClock _clock = new(Start);

    public void Dispose() => _database.Dispose();

    [Fact]
    public async Task Saved_readings_go_out_batch_after_batch_without_a_pause()
    {
        using var subscriber = await TestSubscriber.StartAsync(broker, Ct);
        ReadingMessage[] saved = [.. Enumerable.Range(1, 250).Select(Reading)];
        await _database.Outbox().AddAsync(saved, Ct);
        using var sender = Sender(TestSending.Options(broker, _database));
        using var loop = Loop(sender);

        await loop.StartAsync(Ct);

        await subscriber.CountAsync(250, Ct);
        Assert.Equal(saved, subscriber.Received);
        await loop.StopAsync(Ct);
    }

    [Fact]
    public async Task With_nothing_to_send_the_loop_looks_again_after_a_second()
    {
        using var subscriber = await TestSubscriber.StartAsync(broker, Ct);
        using var sender = Sender(TestSending.Options(broker, _database));
        using var loop = Loop(sender);
        await loop.StartAsync(Ct);
        await _clock.NextTimerAsync(Ct);
        await _database.Outbox().AddAsync([Reading(1)], Ct);

        _clock.Advance(TimeSpan.FromMilliseconds(900));
        await Task.Delay(200, Ct);
        var early = subscriber.Received.Count;
        _clock.Advance(TimeSpan.FromMilliseconds(100));

        await subscriber.CountAsync(1, Ct);
        Assert.Equal(0, early);
        await loop.StopAsync(Ct);
    }

    [Fact]
    public async Task After_a_failure_the_loop_tries_again_after_five_seconds()
    {
        using var subscriber = await TestSubscriber.StartAsync(broker, Ct);
        await _database.Outbox().AddAsync([Reading(1)], Ct);
        var options = TestSending.Options(broker, _database);
        options.Broker.Password = "wrong";
        using var sender = Sender(options);
        using var loop = Loop(sender);
        await loop.StartAsync(Ct);
        await _clock.NextTimerAsync(Ct);
        options.Broker.Password = BrokerFixture.CollectorPassword;

        _clock.Advance(TimeSpan.FromSeconds(4));
        await Task.Delay(200, Ct);
        var early = subscriber.Received.Count;
        _clock.Advance(TimeSpan.FromSeconds(1));

        await subscriber.CountAsync(1, Ct);
        Assert.Equal(0, early);
        await loop.StopAsync(Ct);
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static ReadingMessage Reading(int round) => new(1, Start.AddSeconds(10 * round), 4.0m);

    private ReadingSender Sender(CollectorOptions options) =>
        new(_database.Outbox(), Options.Create(options), new RecordingLogger<ReadingSender>());

    private SendLoop Loop(ReadingSender sender) =>
        new(sender, _clock, Options.Create(new CollectorOptions()));
}
