using ColdRoom.Application;
using ColdRoom.Application.Readings;
using ColdRoom.Contracts;
using ColdRoom.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;

namespace ColdRoom.Api.Tests;

[Collection(ServerCollection.Name)]
public sealed class RecordReadingTests(DatabaseFixture fixture) : IAsyncLifetime
{
    private const int Fish = 4;
    private static readonly DateTimeOffset Start = new(2026, 3, 1, 8, 0, 0, TimeSpan.Zero);

    private readonly FakeTimeProvider _clock = new(Start);
    private TestDatabase _database = null!;

    public async ValueTask InitializeAsync()
    {
        _database = await TestDatabase.CreateAsync(fixture, Ct);
        await using var context = _database.Context();
        context.Rooms.Add(Room.Create(Fish, "Fish", -1.0m, 3.0m, Start).Value);
        await context.SaveChangesAsync(Ct);
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task A_reading_is_stored_and_becomes_the_current_temperature()
    {
        var result = await RecordAsync(At(0, 10), 1.2m);

        Assert.Equal(RecordReadingOutcome.Stored, result.Outcome);
        Assert.Empty(result.ChangedAlarmIds);
        var reading = Assert.Single(await ReadingsAsync());
        Assert.Equal((Fish, At(0, 10), 1.2m), (reading.RoomId, reading.MeasuredAt, reading.Temperature));
        var room = await RoomAsync();
        Assert.Equal(1.2m, room.CurrentTemperature);
        Assert.Equal(At(0, 10), room.LatestReadingAt);
    }

    [Fact]
    public async Task A_reading_that_arrives_twice_is_stored_once()
    {
        await RecordAsync(At(0, 10), 1.2m);

        var again = await RecordAsync(At(0, 10), 1.2m);

        Assert.Equal(RecordReadingOutcome.AlreadyStored, again.Outcome);
        Assert.Empty(again.ChangedAlarmIds);
        Assert.Single(await ReadingsAsync());
    }

    [Fact]
    public async Task The_reading_that_started_an_alarm_changes_nothing_when_it_arrives_again()
    {
        await WarmAsync(from: 0, to: 10);
        var before = await RoomAsync();

        var again = await RecordAsync(At(10, 0), 9.0m);

        Assert.Equal(RecordReadingOutcome.AlreadyStored, again.Outcome);
        var room = await RoomAsync();
        var alarm = Assert.Single(room.Alarms);
        Assert.Equal(before.Alarms.Single().Id, alarm.Id);
        Assert.Equal(At(10, 0), alarm.StartedAt);
        Assert.True(alarm.IsOpen);
        Assert.Equal(before.OutsideSince, room.OutsideSince);
        Assert.Equal(before.LatestReadingAt, room.LatestReadingAt);
        Assert.Equal(11, (await ReadingsAsync()).Count);
    }

    [Fact]
    public async Task An_out_of_order_reading_is_stored_and_changes_nothing()
    {
        await RecordAsync(At(1, 0), 1.0m);
        await RecordAsync(At(2, 0), 1.5m);

        var result = await RecordAsync(At(1, 30), 9.0m);

        Assert.Equal(RecordReadingOutcome.Stored, result.Outcome);
        Assert.Equal([At(1, 0), At(1, 30), At(2, 0)], (await ReadingsAsync()).Select(reading => reading.MeasuredAt));
        var room = await RoomAsync();
        Assert.Equal(1.5m, room.CurrentTemperature);
        Assert.Equal(At(2, 0), room.LatestReadingAt);
        Assert.Null(room.OutsideSince);
    }

    [Fact]
    public async Task An_out_of_order_reading_that_arrives_twice_is_stored_once()
    {
        await RecordAsync(At(2, 0), 1.5m);
        await RecordAsync(At(1, 30), 1.1m);

        var again = await RecordAsync(At(1, 30), 1.1m);

        Assert.Equal(RecordReadingOutcome.AlreadyStored, again.Outcome);
        Assert.Equal(2, (await ReadingsAsync()).Count);
    }

    [Fact]
    public async Task A_late_batch_records_an_alarm_that_already_ended()
    {
        await RecordAsync(At(0, 0), 1.0m);
        _clock.SetUtcNow(At(30, 0));

        await RecordAsync(At(2, 0), 9.0m);
        await RecordAsync(At(6, 0), 9.0m);
        await RecordAsync(At(10, 0), 9.0m);
        var started = await RecordAsync(At(12, 0), 9.0m);
        var ended = await RecordAsync(At(16, 0), 1.0m);

        var alarm = Assert.Single((await RoomAsync()).Alarms);
        Assert.Equal(AlarmType.Temperature, alarm.Type);
        Assert.Equal(At(12, 0), alarm.StartedAt);
        Assert.Equal(At(16, 0), alarm.EndedAt);
        Assert.Equal([alarm.Id], started.ChangedAlarmIds);
        Assert.Equal([alarm.Id], ended.ChangedAlarmIds);
        Assert.Equal(6, (await ReadingsAsync()).Count);
    }

    [Fact]
    public async Task A_room_that_is_warm_again_after_an_ended_alarm_gets_a_second_alarm()
    {
        await WarmAsync(from: 0, to: 10);
        await RecordAsync(At(11, 0), 1.0m);

        await WarmAsync(from: 12, to: 22);
        var more = await RecordAsync(At(23, 0), 9.0m);

        var alarms = (await RoomAsync()).Alarms.OrderBy(alarm => alarm.StartedAt).ToList();
        Assert.Equal(2, alarms.Count);
        Assert.Equal((At(10, 0), At(11, 0)), (alarms[0].StartedAt, alarms[0].EndedAt));
        Assert.Equal((At(22, 0), null), (alarms[1].StartedAt, alarms[1].EndedAt));
        Assert.Empty(more.ChangedAlarmIds);
    }

    [Fact]
    public async Task A_fresh_reading_ends_the_no_data_alarm()
    {
        await RecordAsync(At(0, 0), 1.0m);
        await using (var context = _database.Context())
        {
            var room = await context.Rooms.SingleAsync(Ct);
            room.CheckSilence(At(6, 0));
            await context.SaveChangesAsync(Ct);
        }

        _clock.SetUtcNow(At(8, 0));
        var result = await RecordAsync(At(7, 55), 1.0m);

        var alarm = Assert.Single((await RoomAsync()).Alarms);
        Assert.Equal(AlarmType.NoData, alarm.Type);
        Assert.Equal(At(5, 0), alarm.StartedAt);
        Assert.Equal(At(8, 0), alarm.EndedAt);
        Assert.Equal([alarm.Id], result.ChangedAlarmIds);
    }

    [Fact]
    public async Task A_reading_of_an_unknown_room_is_not_stored()
    {
        var result = await HandleAsync(new ReadingMessage(99, At(0, 10), 1.0m));

        Assert.Equal(RecordReadingOutcome.UnknownRoom, result.Outcome);
        Assert.Empty(await ReadingsAsync());
    }

    [Fact]
    public async Task A_reading_measured_more_than_a_minute_ahead_is_not_stored()
    {
        _clock.SetUtcNow(At(1, 0));

        var result = await HandleAsync(new ReadingMessage(Fish, At(2, 1), 9.0m));

        Assert.Equal(RecordReadingOutcome.FromTheFuture, result.Outcome);
        Assert.Empty(await ReadingsAsync());
        var room = await RoomAsync();
        Assert.Null(room.CurrentTemperature);
        Assert.Null(room.LatestReadingAt);
    }

    [Fact]
    public async Task A_reading_measured_exactly_a_minute_ahead_is_stored()
    {
        _clock.SetUtcNow(At(1, 0));

        var result = await HandleAsync(new ReadingMessage(Fish, At(2, 0), 1.0m));

        Assert.Equal(RecordReadingOutcome.Stored, result.Outcome);
        Assert.Single(await ReadingsAsync());
    }

    [Theory]
    [InlineData("-100.1")]
    [InlineData("100.1")]
    [InlineData("-100.01")]
    [InlineData("100.01")]
    [InlineData("1000")]
    [InlineData("-79228162514264337593543950335")]
    [InlineData("79228162514264337593543950335")]
    public async Task A_temperature_below_minus_100_or_above_100_is_not_stored(string temperature)
    {
        var result = await RecordAsync(At(0, 10), Number(temperature));

        Assert.Equal(RecordReadingOutcome.OutOfRange, result.Outcome);
        Assert.Empty(await ReadingsAsync());
        Assert.Null((await RoomAsync()).CurrentTemperature);

        var good = await RecordAsync(At(0, 20), 1.0m);
        Assert.Equal(RecordReadingOutcome.Stored, good.Outcome);
    }

    [Theory]
    [InlineData("-100.0")]
    [InlineData("100.0")]
    [InlineData("99.96")]
    public async Task A_temperature_of_exactly_minus_100_or_100_is_stored(string temperature)
    {
        var result = await RecordAsync(At(0, 10), Number(temperature));

        Assert.Equal(RecordReadingOutcome.Stored, result.Outcome);
        var reading = Assert.Single(await ReadingsAsync());
        Assert.Equal(Math.Round(Number(temperature), 1, MidpointRounding.AwayFromZero), reading.Temperature);
    }

    [Fact]
    public async Task A_measured_time_with_an_offset_is_stored_as_the_same_moment_in_UTC()
    {
        var local = new DateTimeOffset(2026, 3, 1, 10, 0, 10, TimeSpan.FromHours(2));

        var first = await RecordAsync(local, 1.0m);
        var again = await RecordAsync(At(0, 10), 1.0m);

        Assert.Equal(RecordReadingOutcome.Stored, first.Outcome);
        Assert.Equal(RecordReadingOutcome.AlreadyStored, again.Outcome);
        Assert.Equal(At(0, 10), Assert.Single(await ReadingsAsync()).MeasuredAt);
    }

    // PostgreSQL keeps microseconds, .NET keeps a tenth of that.
    [Fact]
    public async Task A_measured_time_finer_than_the_database_keeps_is_still_stored_once()
    {
        var fine = At(0, 10).AddTicks(1_234_567);

        var first = await RecordAsync(fine, 1.0m);
        var again = await RecordAsync(fine, 1.0m);
        var next = await RecordAsync(fine.AddTicks(10), 1.1m);

        Assert.Equal(RecordReadingOutcome.Stored, first.Outcome);
        Assert.Equal(RecordReadingOutcome.AlreadyStored, again.Outcome);
        Assert.Equal(RecordReadingOutcome.Stored, next.Outcome);
        Assert.Equal(
            [At(0, 10).AddTicks(1_234_560), At(0, 10).AddTicks(1_234_570)],
            (await ReadingsAsync()).Select(reading => reading.MeasuredAt));
    }

    [Fact]
    public async Task The_earliest_time_there_is_can_be_stored()
    {
        await RecordAsync(At(0, 10), 1.0m);

        var first = await RecordAsync(DateTimeOffset.MinValue, 1.0m);
        var again = await RecordAsync(DateTimeOffset.MinValue, 1.0m);
        var good = await RecordAsync(At(0, 20), 1.1m);

        Assert.Equal(RecordReadingOutcome.Stored, first.Outcome);
        Assert.Equal(RecordReadingOutcome.AlreadyStored, again.Outcome);
        Assert.Equal(RecordReadingOutcome.Stored, good.Outcome);
        Assert.Equal(3, (await ReadingsAsync()).Count);
    }

    [Fact]
    public async Task The_earliest_time_there_is_can_be_the_first_reading_of_a_room()
    {
        var first = await RecordAsync(DateTimeOffset.MinValue, 9.0m);
        var good = await RecordAsync(At(0, 20), 1.1m);

        Assert.Equal(RecordReadingOutcome.Stored, first.Outcome);
        Assert.Equal(RecordReadingOutcome.Stored, good.Outcome);
        Assert.Equal(1.1m, (await RoomAsync()).CurrentTemperature);
    }

    [Fact]
    public async Task The_latest_time_there_is_is_from_the_future()
    {
        var result = await HandleAsync(new ReadingMessage(Fish, DateTimeOffset.MaxValue, 1.0m));

        Assert.Equal(RecordReadingOutcome.FromTheFuture, result.Outcome);
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static DateTimeOffset At(int minutes, int seconds) => Start.AddMinutes(minutes).AddSeconds(seconds);

    private static decimal Number(string text) => decimal.Parse(text, System.Globalization.CultureInfo.InvariantCulture);

    // The reading arrives the moment it was measured, or now when the clock is already past that.
    private Task<RecordReadingResult> RecordAsync(DateTimeOffset measuredAt, decimal temperature)
    {
        if (measuredAt > _clock.GetUtcNow())
        {
            _clock.SetUtcNow(measuredAt);
        }

        return HandleAsync(new ReadingMessage(Fish, measuredAt, temperature));
    }

    // A new context for each reading, as the receiver does for each message.
    private async Task<RecordReadingResult> HandleAsync(ReadingMessage message)
    {
        await using var context = _database.Context();
        return await new RecordReadingHandler(context, _clock, new WriteLock()).HandleAsync(message, Ct);
    }

    // One warm reading a minute. The alarm starts with the reading 10 minutes after the first.
    private async Task WarmAsync(int from, int to)
    {
        for (var minute = from; minute <= to; minute++)
        {
            await RecordAsync(At(minute, 0), 9.0m);
        }
    }

    private async Task<List<Reading>> ReadingsAsync()
    {
        await using var context = _database.Context();
        return await context.Readings.OrderBy(reading => reading.MeasuredAt).ToListAsync(Ct);
    }

    private async Task<Room> RoomAsync()
    {
        await using var context = _database.Context();
        return await context.Rooms.Include(room => room.Alarms).SingleAsync(room => room.Id == Fish, Ct);
    }
}
