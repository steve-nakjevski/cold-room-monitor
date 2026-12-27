using ColdRoom.Api.Silence;
using ColdRoom.Contracts;
using ColdRoom.Domain;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using MQTTnet;

namespace ColdRoom.Api.Tests;

/// <summary>The running server looks for quiet rooms on its own. The rooms are the 12 seeded ones, created at 08:00.</summary>
[Collection(ServerCollection.Name)]
public sealed class SilenceLoopTests(BrokerFixture broker, DatabaseFixture databases) : IAsyncDisposable
{
    private const int Dairy = 1;
    private const int Fish = 4;

    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(10);

    private readonly TestSite _site = new(databases, broker);

    public ValueTask DisposeAsync() => _site.DisposeAsync();

    [Fact]
    public async Task Readings_that_waited_at_the_broker_are_stored_before_any_room_is_called_quiet()
    {
        var first = await StartAsync();
        await SendAndStoreAsync(TestSite.Start);
        await first.DisposeAsync();
        _site.Clock.Advance(TimeSpan.FromHours(1));
        ReadingMessage[] waiting =
        [
            .. Enumerable.Range(0, 100).Select(round => Reading(TestSite.Start.AddMinutes(10).AddSeconds(30 * round))),
        ];
        foreach (var reading in waiting)
        {
            Assert.Equal(MqttClientPublishReasonCode.Success, await _site.Publisher.PublishAsync(reading, Ct));
        }

        await StartAsync();
        await _site.StoredAsync(waiting[^1], Ct);

        // The collector goes on sending while the server waits with its first check.
        _site.Clock.Advance(AlarmRules.Silence - Interval);
        await SendAndStoreAsync(_site.Clock.GetUtcNow());
        _site.Clock.Advance(Interval);
        await AlarmOfAsync(Dairy);

        Assert.Empty((await _site.RoomAsync(Fish, Ct)).Alarms);
    }

    [Fact]
    public async Task A_room_that_stayed_quiet_gets_its_alarm_5_minutes_after_the_start_with_the_start_time_from_the_rule()
    {
        await (await StartAsync()).DisposeAsync();
        _site.Clock.Advance(TimeSpan.FromHours(1));
        await StartAsync();

        // One second before the 5 minutes are over a reading is stored, and still no room is called quiet.
        _site.Clock.Advance(AlarmRules.Silence - TimeSpan.FromSeconds(1));
        await SendAndStoreAsync(_site.Clock.GetUtcNow());
        Assert.Empty(await AlarmsAsync());

        _site.Clock.Advance(TimeSpan.FromSeconds(1));
        await AlarmOfAsync(Dairy);

        var alarms = await AlarmsAsync();
        Assert.Equal(
            Enumerable.Range(1, 12).Except([Fish]),
            alarms.Select(alarm => alarm.RoomId).Order());
        Assert.All(alarms, alarm => Assert.Equal(
            (AlarmType.NoData, TestSite.Start + AlarmRules.Silence, null),
            (alarm.Type, alarm.StartedAt, alarm.EndedAt)));
    }

    [Fact]
    public async Task The_check_runs_again_every_10_seconds_and_a_fresh_reading_ends_the_alarm()
    {
        await StartAsync();
        _site.Clock.Advance(AlarmRules.Silence - Interval);
        var last = _site.Clock.GetUtcNow();
        await SendAndStoreAsync(last);
        _site.Clock.Advance(Interval);
        await AlarmOfAsync(Dairy);

        // Fish sends nothing more. Its 5 minutes are over 10 seconds after the checks before had their time to run.
        _site.Clock.Advance(AlarmRules.Silence - Interval - Interval);
        await Task.Delay(TimeSpan.FromMilliseconds(500), Ct);
        _site.Clock.Advance(Interval);
        await AlarmOfAsync(Fish);
        var started = Assert.Single((await _site.RoomAsync(Fish, Ct)).Alarms);
        Assert.Equal((AlarmType.NoData, last + AlarmRules.Silence, null), (started.Type, started.StartedAt, started.EndedAt));

        _site.Clock.Advance(TimeSpan.FromSeconds(3));
        await SendAndStoreAsync(_site.Clock.GetUtcNow());

        var ended = Assert.Single((await _site.RoomAsync(Fish, Ct)).Alarms);
        Assert.Equal(_site.Clock.GetUtcNow(), ended.EndedAt);
    }

    [Fact]
    public async Task A_check_that_fails_is_logged_and_the_next_one_runs()
    {
        await StartAsync();

        await databases.StopAsync(Ct);
        try
        {
            _site.Clock.Advance(AlarmRules.Silence);
            await _site.Logs.WaitForAsync<SilenceLoop>(LogLevel.Error, Ct);
        }
        finally
        {
            await databases.StartAsync(Ct);
        }

        await Poll.UntilAsync(
            async () =>
            {
                _site.Clock.Advance(TimeSpan.FromSeconds(1));
                return (await AlarmsAsync()).Count == 12;
            },
            Ct);
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static ReadingMessage Reading(DateTimeOffset measuredAt) => new(Fish, measuredAt, 1.5m);

    /// <summary>Starts the server and waits until its silence loop has set its timer, so the clock can be moved.</summary>
    private async Task<WebApplicationFactory<Program>> StartAsync()
    {
        var server = _site.StartServer();
        await _site.Clock.NextTimerAsync(Ct);
        return server;
    }

    private async Task SendAndStoreAsync(DateTimeOffset measuredAt)
    {
        await _site.Publisher.SendAsync(Reading(measuredAt), Ct);
        await _site.StoredAsync(Reading(measuredAt), Ct);
    }

    private Task AlarmOfAsync(int roomId) =>
        Poll.UntilAsync(async () => (await _site.RoomAsync(roomId, Ct)).Alarms.Count > 0, Ct);

    private async Task<List<Alarm>> AlarmsAsync()
    {
        await using var database = _site.Database();
        return await database.Alarms.ToListAsync(Ct);
    }
}
