using ColdRoom.Collector.Sending;
using ColdRoom.Contracts;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ColdRoom.Collector.Tests;

[Collection(BrokerCollection.Name)]
public sealed class ReadingSenderTests(BrokerFixture broker) : IDisposable
{
    private static readonly DateTimeOffset Start = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private readonly TempDatabase _database = new();
    private readonly RecordingLogger<ReadingSender> _logger = new();

    public void Dispose() => _database.Dispose();

    [Fact]
    public async Task A_reading_the_broker_accepted_leaves_the_file()
    {
        using var reader = await TestSubscriber.StartAsync(broker, Ct);
        await _database.Outbox().AddAsync([Reading(4, seconds: 10)], Ct);
        using var sender = Sender();

        var result = await sender.SendPendingAsync(Ct);

        Assert.Equal(new SendResult(Sent: 1, Failed: false), result);
        Assert.Equal(0, await _database.Outbox().CountAsync(Ct));
    }

    [Fact]
    public async Task While_the_broker_is_away_nothing_is_sent_and_nothing_is_lost()
    {
        var saved = new[] { Reading(4, seconds: 10), Reading(5, seconds: 10), Reading(4, seconds: 20) };
        await _database.Outbox().AddAsync(saved, Ct);
        using var sender = Sender(options => options.Port = BrokerFixture.FreePort());

        var result = await sender.SendPendingAsync(Ct);

        Assert.Equal(new SendResult(Sent: 0, Failed: true), result);
        Assert.Equal(saved, await _database.Outbox().OldestAsync(100, Ct));
    }

    [Fact]
    public async Task A_broker_that_stays_away_is_logged_once()
    {
        await _database.Outbox().AddAsync([Reading(4, seconds: 10)], Ct);
        using var sender = Sender(options => options.Port = BrokerFixture.FreePort());

        await sender.SendPendingAsync(Ct);
        await sender.SendPendingAsync(Ct);
        await sender.SendPendingAsync(Ct);

        Assert.Single(_logger.Entries, entry => entry.Level == LogLevel.Warning);
    }

    [Fact]
    public async Task A_refused_login_keeps_the_readings_and_logs_the_reason()
    {
        await _database.Outbox().AddAsync([Reading(4, seconds: 10)], Ct);
        using var sender = Sender(options => options.Password = "wrong");

        var result = await sender.SendPendingAsync(Ct);

        Assert.Equal(new SendResult(Sent: 0, Failed: true), result);
        Assert.Equal(1, await _database.Outbox().CountAsync(Ct));
        Assert.Contains("NotAuthorized", Assert.Single(_logger.Entries).Message);
    }

    [Fact]
    public async Task A_reading_the_broker_refused_stays_in_the_file()
    {
        // The server's login may not send readings, so the broker answers each one with "not authorized".
        await _database.Outbox().AddAsync([Reading(4, seconds: 10), Reading(5, seconds: 10)], Ct);
        using var sender = Sender(options =>
        {
            options.Username = "server";
            options.Password = BrokerFixture.ServerPassword;
        });

        var result = await sender.SendPendingAsync(Ct);

        Assert.Equal(new SendResult(Sent: 0, Failed: true), result);
        Assert.Equal(2, await _database.Outbox().CountAsync(Ct));
        Assert.Contains("NotAuthorized", Assert.Single(_logger.Entries).Message);
    }

    [Fact]
    public async Task A_reading_nobody_is_subscribed_for_stays_in_the_file()
    {
        // The broker answers "no matching subscribers" and throws the reading away.
        await _database.Outbox().AddAsync([Reading(4, seconds: 10), Reading(5, seconds: 10)], Ct);
        using var sender = Sender();

        var result = await sender.SendPendingAsync(Ct);

        Assert.Equal(new SendResult(Sent: 0, Failed: true), result);
        Assert.Equal(2, await _database.Outbox().CountAsync(Ct));
        Assert.Contains("no reader", Assert.Single(_logger.Entries).Message);
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static ReadingMessage Reading(int room, int seconds) => new(room, Start.AddSeconds(seconds), 4.0m);

    private ReadingSender Sender(Action<BrokerOptions>? change = null)
    {
        var options = TestSending.Options(broker, _database);
        change?.Invoke(options.Broker);

        return new ReadingSender(_database.Outbox(), Options.Create(options), _logger);
    }
}
