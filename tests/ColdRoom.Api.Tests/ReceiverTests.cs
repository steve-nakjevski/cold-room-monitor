using System.Globalization;
using System.Net;
using System.Net.Sockets;
using ColdRoom.Api.Receiving;
using ColdRoom.Collector.Sending;
using ColdRoom.Contracts;
using ColdRoom.Domain;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MQTTnet;
using MQTTnet.Exceptions;
using MQTTnet.Protocol;

namespace ColdRoom.Api.Tests;

/// <summary>The real server reads from the real broker and stores in the real database.</summary>
[Collection(ServerCollection.Name)]
public sealed class ReceiverTests(BrokerFixture broker, DatabaseFixture databases) : IAsyncDisposable
{
    // The seeded room 4, Fish, allows -1.0 to 3.0.
    private const int Fish = 4;

    private static readonly DateTimeOffset First = TestSite.Start.AddHours(-2);

    private readonly TestSite _site = new(databases, broker);

    public static TheoryData<int, string> BrokenMessages => new()
    {
        { Fish, "it is warm" },
        { Fish, "" },
        { Fish, "null" },
        { Fish, "{}" },
        { Fish, "[]" },
        { Fish, """{"measuredAt":"2026-03-01T07:00:00+00:00","temperature":1.5}""" },
        { Fish, """{"roomId":4,"temperature":1.5}""" },
        { Fish, """{"roomId":4,"measuredAt":"2026-03-01T07:00:00+00:00"}""" },
        { Fish, """{"roomId":4,"measuredAt":"2026-03-01T07:00:00+00:00","temperature":null}""" },
        { Fish, """{"roomId":4,"measuredAt":"2026-03-01T07:00:00+00:00","temperature":"warm"}""" },
        { Fish, """{"roomId":4,"measuredAt":"yesterday","temperature":1.5}""" },
        { Fish, """{"roomId":4,"measuredAt":"0001-01-01T00:00:00+02:00","temperature":1.5}""" },
        { Fish, """{"roomId":4.5,"measuredAt":"2026-03-01T07:00:00+00:00","temperature":1.5}""" },
        { Fish, """{"roomId":4,"measuredAt":"2026-03-01T07:00:00+00:00","temperature":100.1}""" },
        { Fish, """{"roomId":4,"measuredAt":"2026-03-01T07:00:00+00:00","temperature":-100.1}""" },
        { Fish, """{"roomId":4,"measuredAt":"2026-03-01T07:00:00+00:00","temperature":1e40}""" },
        { Fish, """{"roomId":4,"measuredAt":"2026-03-01T08:02:00+00:00","temperature":1.5}""" },
        { 99, """{"roomId":99,"measuredAt":"2026-03-01T07:00:00+00:00","temperature":1.5}""" },
        { 5, """{"roomId":4,"measuredAt":"2026-03-01T07:00:00+00:00","temperature":1.5}""" },
    };

    public ValueTask DisposeAsync() => _site.DisposeAsync();

    [Fact]
    public async Task A_reading_from_the_broker_is_stored_and_is_the_current_temperature()
    {
        _site.StartServer();

        await _site.Publisher.SendAsync(Reading(0, 1.7m), Ct);

        await _site.StoredAsync(Reading(0), Ct);
        Assert.Equal(1.7m, (await _site.RoomAsync(Fish, Ct)).CurrentTemperature);
        Assert.Empty(_site.Logs.Of<ReadingReceiver>(LogLevel.Warning));
    }

    [Fact]
    public async Task Readings_are_handled_one_after_the_other_in_the_order_they_arrive()
    {
        _site.StartServer();

        // Ten seconds apart: warm for 11 minutes, then normal.
        ReadingMessage[] readings =
        [
            .. from round in Enumerable.Range(0, 70)
               select Reading(round, round < 66 ? 9.0m : 1.0m + ((round - 66) / 10m)),
        ];
        foreach (var reading in readings)
        {
            await _site.Publisher.SendAsync(reading, Ct);
        }

        await _site.StoredAsync(readings[^1], Ct);
        var room = await _site.RoomAsync(Fish, Ct);
        var alarm = Assert.Single(room.Alarms);
        Assert.Equal(AlarmType.Temperature, alarm.Type);
        Assert.Equal(First.AddMinutes(10), alarm.StartedAt);
        Assert.Equal(First.AddMinutes(11), alarm.EndedAt);
        Assert.Equal(1.3m, room.CurrentTemperature);
        Assert.Equal(readings.Select(reading => reading.MeasuredAt), await StoredTimesAsync());
    }

    [Fact]
    public async Task Readings_sent_while_the_server_is_away_are_stored_when_it_returns()
    {
        var server = _site.StartServer();
        await _site.Publisher.SendAsync(Reading(0), Ct);
        await _site.StoredAsync(Reading(0), Ct);
        await server.DisposeAsync();

        ReadingMessage[] waiting = [.. Enumerable.Range(1, 500).Select(round => Reading(round))];
        using var file = new TempDatabase();
        await file.Outbox().AddAsync(waiting, Ct);
        using (var sender = new ReadingSender(
            file.Outbox(), Options.Create(TestSending.Options(broker, file)), new RecordingLogger<ReadingSender>()))
        {
            // The sender stops when the broker has no reader for a reading. Here it must take all of them.
            await sender.SendAllAsync(Ct);
        }

        _site.StartServer();

        await _site.StoredAsync(waiting[^1], Ct);
        Assert.Equal([Reading(0).MeasuredAt, .. waiting.Select(reading => reading.MeasuredAt)], await StoredTimesAsync());
    }

    [Fact]
    public async Task A_reading_that_was_not_saved_is_not_confirmed_and_comes_again_after_a_restart()
    {
        var server = _site.StartServer();
        await _site.Publisher.SendAsync(Reading(0), Ct);
        await _site.StoredAsync(Reading(0), Ct);

        await databases.StopAsync(Ct);
        try
        {
            await PublishTakenAsync(Reading(1), Reading(2), Reading(3));
            await _site.Logs.WaitForAsync<ReadingReceiver>(LogLevel.Warning, Ct);
            await server.DisposeAsync();
        }
        finally
        {
            await databases.StartAsync(Ct);
        }

        _site.StartServer();

        await _site.StoredAsync(Reading(3), Ct);
        Assert.Equal(
            [Reading(0).MeasuredAt, Reading(1).MeasuredAt, Reading(2).MeasuredAt, Reading(3).MeasuredAt],
            await StoredTimesAsync());
    }

    [Fact]
    public async Task The_running_server_stores_the_waiting_readings_after_the_database_is_back()
    {
        _site.StartServer();
        await _site.Publisher.SendAsync(Reading(0), Ct);
        await _site.StoredAsync(Reading(0), Ct);

        await databases.StopAsync(Ct);
        try
        {
            await PublishTakenAsync(Reading(1), Reading(2), Reading(3, 2.2m));
            await _site.Logs.WaitForAsync<ReadingReceiver>(LogLevel.Warning, Ct);

            // Two more tries while the database is still away.
            await Poll.UntilAsync(
                () =>
                {
                    _site.Clock.Advance(TimeSpan.FromSeconds(1));
                    return Task.FromResult(_site.Logs.Of<ReadingReceiver>(LogLevel.Debug).Count >= 2);
                },
                Ct);
        }
        finally
        {
            await databases.StartAsync(Ct);
        }

        await AdvanceUntilStoredAsync(Reading(3));

        Assert.Equal(
            [Reading(0).MeasuredAt, Reading(1).MeasuredAt, Reading(2).MeasuredAt, Reading(3).MeasuredAt],
            await StoredTimesAsync());
        Assert.Equal(2.2m, (await _site.RoomAsync(Fish, Ct)).CurrentTemperature);
        Assert.Single(_site.Logs.Of<ReadingReceiver>(LogLevel.Warning));
        Assert.Single(_site.Logs.Of<ReadingReceiver>(LogLevel.Information));
    }

    [Theory]
    [MemberData(nameof(BrokenMessages))]
    public async Task A_broken_message_is_logged_and_skipped_and_the_reading_after_it_is_stored(int topicRoom, string payload)
    {
        _site.StartServer();
        await _site.Publisher.SendAsync(Reading(0), Ct);

        Assert.Equal(
            MqttClientPublishReasonCode.Success,
            await _site.Publisher.PublishAsync(Topics.Readings(topicRoom), payload, Ct));
        await _site.Publisher.SendAsync(Reading(1), Ct);

        await _site.StoredAsync(Reading(1), Ct);
        Assert.Equal([Reading(0).MeasuredAt, Reading(1).MeasuredAt], await StoredTimesAsync());
        var warning = Assert.Single(_site.Logs.Of<ReadingReceiver>(LogLevel.Warning));
        Assert.Contains(Topics.Readings(topicRoom), warning);
    }

    [Fact]
    public async Task A_skipped_message_does_not_come_again_after_a_restart()
    {
        var server = _site.StartServer();
        await _site.Publisher.SendAsync(Reading(0), Ct);
        await _site.Publisher.PublishAsync(Topics.Readings(Fish), "it is warm", Ct);
        await _site.Publisher.SendAsync(Reading(1), Ct);
        await _site.StoredAsync(Reading(1), Ct);
        await server.DisposeAsync();

        _site.StartServer();
        await _site.Publisher.SendAsync(Reading(2), Ct);

        await _site.StoredAsync(Reading(2), Ct);
        Assert.Single(_site.Logs.Of<ReadingReceiver>(LogLevel.Warning));
    }

    [Fact]
    public async Task The_same_message_twice_is_stored_once()
    {
        _site.StartServer();

        await _site.Publisher.SendAsync(Reading(0, 1.1m), Ct);
        await _site.Publisher.SendAsync(Reading(0, 1.1m), Ct);
        await _site.Publisher.SendAsync(Reading(1), Ct);

        await _site.StoredAsync(Reading(1), Ct);
        Assert.Equal([Reading(0).MeasuredAt, Reading(1).MeasuredAt], await StoredTimesAsync());
        Assert.Empty(_site.Logs.Of<ReadingReceiver>(LogLevel.Warning));
    }

    [Fact]
    public async Task A_login_the_broker_refuses_is_logged_and_does_not_stop_the_server()
    {
        var server = _site.StartServer(settings: ("Broker:Password", "wrong"));

        await _site.Logs.WaitForAsync<ReadingReceiver>(LogLevel.Warning, Ct);

        var lifetime = server.Services.GetRequiredService<IHostApplicationLifetime>();
        Assert.False(lifetime.ApplicationStopping.IsCancellationRequested);
        Assert.DoesNotContain("wrong", Assert.Single(_site.Logs.Of<ReadingReceiver>(LogLevel.Warning)));
    }

    [Fact]
    public async Task The_server_stops_without_an_error_while_it_is_still_connecting_to_the_broker()
    {
        // Takes the connection and never answers, so the server is stopped in the middle of its login.
        using var silent = new TcpListener(IPAddress.Loopback, 0);
        silent.Start();
        var port = ((IPEndPoint)silent.LocalEndpoint).Port.ToString(CultureInfo.InvariantCulture);
        var server = _site.StartServer(settings: ("Broker:Port", port));
        using var connection = await silent.AcceptTcpClientAsync(Ct);

        await server.DisposeAsync();

        Assert.Empty(_site.Logs.Of<ReadingReceiver>(LogLevel.Warning));
    }

    [Fact]
    public async Task The_server_reads_again_after_the_broker_was_away()
    {
        _site.StartServer();
        await _site.Publisher.SendAsync(Reading(0), Ct);
        await _site.StoredAsync(Reading(0), Ct);

        await broker.StopAsync(Ct);
        try
        {
            await _site.Logs.WaitForAsync<ReadingReceiver>(LogLevel.Warning, Ct);
        }
        finally
        {
            await broker.StartAsync(Ct);
        }

        await Poll.UntilAsync(
            async () =>
            {
                _site.Clock.Advance(TimeSpan.FromSeconds(1));
                try
                {
                    return await _site.Publisher.PublishAsync(Reading(1), Ct) == MqttClientPublishReasonCode.Success;
                }
                catch (MqttCommunicationException)
                {
                    return false;
                }
            },
            Ct);
        await AdvanceUntilStoredAsync(Reading(1));

        Assert.Single(_site.Logs.Of<ReadingReceiver>(LogLevel.Warning));
        Assert.Single(_site.Logs.Of<ReadingReceiver>(LogLevel.Information));
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static ReadingMessage Reading(int round, decimal temperature = 1.5m) =>
        new(Fish, First.AddSeconds(10 * round), temperature);

    private async Task<IEnumerable<DateTimeOffset>> StoredTimesAsync() =>
        (await _site.ReadingsAsync(Ct)).Select(reading => reading.MeasuredAt);

    /// <summary>The broker must take each reading for the server's session, also while the server cannot save.</summary>
    private async Task PublishTakenAsync(params ReadingMessage[] readings)
    {
        foreach (var reading in readings)
        {
            Assert.Equal(MqttClientPublishReasonCode.Success, await _site.Publisher.PublishAsync(reading, Ct));
        }
    }

    /// <summary>The receiver waits on the test clock before it tries again, so the clock moves until it got there.</summary>
    private Task AdvanceUntilStoredAsync(ReadingMessage reading) =>
        Poll.UntilAsync(
            () =>
            {
                _site.Clock.Advance(TimeSpan.FromSeconds(1));
                return _site.IsStoredAsync(reading, Ct);
            },
            Ct);
}
