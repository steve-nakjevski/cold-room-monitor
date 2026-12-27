using ColdRoom.Collector.Sending;
using ColdRoom.Contracts;
using Microsoft.Extensions.Options;

namespace ColdRoom.Collector.Tests;

/// <summary>
/// The alarm rules need readings in measured order. These tests show that saved readings
/// leave oldest first and that a new reading waits behind them.
/// </summary>
[Collection(BrokerCollection.Name)]
public sealed class SendOrderTests(BrokerFixture broker) : IDisposable
{
    private static readonly DateTimeOffset Start = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private readonly TempDatabase _database = new();

    public void Dispose() => _database.Dispose();

    [Fact]
    public async Task Saved_readings_arrive_oldest_first_whatever_order_they_were_saved_in()
    {
        using var subscriber = await TestSubscriber.StartAsync(broker, Ct);
        await _database.Outbox().AddAsync([Reading(2, round: 3), Reading(1, round: 2), Reading(2, round: 1)], Ct);
        await _database.Outbox().AddAsync([Reading(1, round: 3), Reading(2, round: 2), Reading(1, round: 1)], Ct);
        using var sender = Sender();

        await SendAllAsync(sender);

        await subscriber.CountAsync(6, Ct);
        Assert.Equal(
            [
                Reading(1, round: 1), Reading(2, round: 1),
                Reading(1, round: 2), Reading(2, round: 2),
                Reading(1, round: 3), Reading(2, round: 3),
            ],
            subscriber.Received);
        Assert.Equal(0, await _database.Outbox().CountAsync(Ct));
    }

    [Fact]
    public async Task A_new_reading_waits_behind_the_saved_ones()
    {
        using var subscriber = await TestSubscriber.StartAsync(broker, Ct);
        var saved = Rounds(25);
        await _database.Outbox().AddAsync(saved, Ct);
        using var sender = Sender();

        var first = await sender.SendPendingAsync(Ct);
        var fresh = Reading(1, round: 26);
        await _database.Outbox().AddAsync([fresh], Ct);
        await SendAllAsync(sender);

        Assert.Equal(new SendResult(Sent: 100, Failed: false), first);
        await subscriber.CountAsync(251, Ct);
        Assert.Equal([.. saved, fresh], subscriber.Received);
    }

    [Fact]
    public async Task A_new_sender_goes_on_where_the_last_one_stopped()
    {
        using var subscriber = await TestSubscriber.StartAsync(broker, Ct);
        var saved = Rounds(25);
        await _database.Outbox().AddAsync(saved, Ct);

        using (var stopped = Sender())
        {
            await stopped.SendPendingAsync(Ct);
        }

        using var next = Sender();
        await SendAllAsync(next);

        await subscriber.CountAsync(250, Ct);
        Assert.Equal(saved, subscriber.Received);
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static ReadingMessage Reading(int room, int round) => new(room, Start.AddSeconds(10 * round), room + 0.5m);

    /// <summary>Ten rooms for each round, in the order the collector sends them.</summary>
    private static ReadingMessage[] Rounds(int count) =>
    [
        .. from round in Enumerable.Range(1, count)
           from room in Enumerable.Range(1, 10)
           select Reading(room, round),
    ];

    private static async Task SendAllAsync(ReadingSender sender)
    {
        SendResult result;
        do
        {
            result = await sender.SendPendingAsync(Ct);
            Assert.False(result.Failed);
        }
        while (result.Sent > 0);
    }

    private ReadingSender Sender()
    {
        var options = new CollectorOptions { DatabasePath = _database.Path };
        options.Broker.Port = broker.Port;
        options.Broker.Password = BrokerFixture.CollectorPassword;

        return new ReadingSender(_database.Outbox(), Options.Create(options), new RecordingLogger<ReadingSender>());
    }
}
