using ColdRoom.Application;
using ColdRoom.Application.Readings;
using ColdRoom.Application.Silence;
using ColdRoom.Contracts;
using ColdRoom.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;

namespace ColdRoom.Api.Tests;

[Collection(ServerCollection.Name)]
public sealed class CheckSilenceTests(DatabaseFixture fixture) : IAsyncLifetime
{
    private const int Dairy = 1;
    private const int Fish = 4;
    private static readonly DateTimeOffset Start = new(2026, 3, 1, 8, 0, 0, TimeSpan.Zero);

    private readonly FakeTimeProvider _clock = new(Start);
    private readonly WriteLock _writeLock = new();
    private TestDatabase _database = null!;

    public async ValueTask InitializeAsync()
    {
        _database = await TestDatabase.CreateAsync(fixture, Ct);
        await using var context = _database.Context();
        context.Rooms.Add(Room.Create(Dairy, "Dairy", 2.0m, 6.0m, Start).Value);
        context.Rooms.Add(Room.Create(Fish, "Fish", -1.0m, 3.0m, Start).Value);
        await context.SaveChangesAsync(Ct);
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task A_room_that_is_quiet_for_5_minutes_gets_a_no_data_alarm_from_that_moment()
    {
        await RecordAsync(Fish, At(1, 0));
        await RecordAsync(Dairy, At(7, 0));
        _clock.SetUtcNow(At(7, 30));

        var started = await CheckAsync();

        var alarm = Assert.Single((await RoomAsync(Fish)).Alarms);
        Assert.Equal(AlarmType.NoData, alarm.Type);
        Assert.Equal(At(6, 0), alarm.StartedAt);
        Assert.True(alarm.IsOpen);
        Assert.Equal([new StartedAlarm(Fish, alarm.Id)], started);
        Assert.Empty((await RoomAsync(Dairy)).Alarms);
    }

    [Fact]
    public async Task A_room_that_is_quiet_for_a_second_less_gets_no_alarm()
    {
        await RecordAsync(Fish, At(1, 0));
        await RecordAsync(Dairy, At(1, 0));
        _clock.SetUtcNow(At(5, 59));

        var started = await CheckAsync();

        Assert.Empty(started);
        Assert.Empty((await RoomAsync(Fish)).Alarms);
    }

    [Fact]
    public async Task A_room_that_never_sent_a_reading_counts_from_the_time_it_was_created()
    {
        _clock.SetUtcNow(At(5, 0));

        await CheckAsync();

        var alarm = Assert.Single((await RoomAsync(Dairy)).Alarms);
        Assert.Equal(AlarmType.NoData, alarm.Type);
        Assert.Equal(At(5, 0), alarm.StartedAt);
    }

    [Fact]
    public async Task One_check_starts_the_alarm_of_every_quiet_room()
    {
        _clock.SetUtcNow(At(20, 0));

        var started = await CheckAsync();

        Assert.Equal([Dairy, Fish], started.Select(alarm => alarm.RoomId).Order());
        Assert.Single((await RoomAsync(Dairy)).Alarms);
        Assert.Single((await RoomAsync(Fish)).Alarms);
    }

    [Fact]
    public async Task The_next_check_starts_no_second_alarm()
    {
        _clock.SetUtcNow(At(5, 0));
        await CheckAsync();
        _clock.SetUtcNow(At(5, 10));

        var started = await CheckAsync();

        Assert.Empty(started);
        Assert.Single((await RoomAsync(Fish)).Alarms);
    }

    [Fact]
    public async Task A_room_that_goes_quiet_again_gets_a_new_alarm()
    {
        _clock.SetUtcNow(At(5, 0));
        await CheckAsync();
        await RecordAsync(Fish, At(8, 0));
        _clock.SetUtcNow(At(13, 0));

        var started = await CheckAsync();

        var alarms = (await RoomAsync(Fish)).Alarms.OrderBy(alarm => alarm.StartedAt).ToList();
        Assert.Equal(2, alarms.Count);
        Assert.Equal((At(5, 0), At(8, 0)), (alarms[0].StartedAt, alarms[0].EndedAt));
        Assert.Equal((At(13, 0), null), (alarms[1].StartedAt, alarms[1].EndedAt));
        Assert.Equal([new StartedAlarm(Fish, alarms[1].Id)], started);
    }

    [Fact]
    public async Task A_reading_waits_until_a_check_that_is_saving_is_done_and_then_ends_its_alarm()
    {
        await RecordAsync(Fish, At(1, 0));
        _clock.SetUtcNow(At(7, 30));
        await using var gated = _database.GatedContext();
        var checking = new CheckSilenceHandler(gated, _clock, _writeLock).HandleAsync(Ct);
        await gated.SavingAsync(Ct);

        var recording = RecordAsync(Fish, At(7, 30));
        await Task.WhenAny(recording, Task.Delay(TimeSpan.FromSeconds(1), Ct));
        Assert.False(recording.IsCompleted, "The reading was recorded while the check was still saving.");
        gated.Open();
        await checking;
        var recorded = await recording;

        var alarm = Assert.Single((await RoomAsync(Fish)).Alarms);
        Assert.Equal((At(6, 0), At(7, 30)), (alarm.StartedAt, alarm.EndedAt));
        Assert.Equal([alarm.Id], recorded.ChangedAlarmIds);
    }

    [Fact]
    public async Task A_check_waits_until_a_reading_that_is_saving_is_done_and_then_sees_it()
    {
        await RecordAsync(Fish, At(1, 0));
        _clock.SetUtcNow(At(7, 30));
        await using var gated = _database.GatedContext();
        var recording = new RecordReadingHandler(gated, _clock, _writeLock)
            .HandleAsync(new ReadingMessage(Fish, At(7, 30), 1.5m), Ct);
        await gated.SavingAsync(Ct);

        var checking = CheckAsync();
        await Task.WhenAny(checking, Task.Delay(TimeSpan.FromSeconds(1), Ct));
        Assert.False(checking.IsCompleted, "The check ran while the reading was still saving.");
        gated.Open();
        await recording;
        var started = await checking;

        Assert.DoesNotContain(started, alarm => alarm.RoomId == Fish);
        Assert.Empty((await RoomAsync(Fish)).Alarms);
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static DateTimeOffset At(int minutes, int seconds) => Start.AddMinutes(minutes).AddSeconds(seconds);

    // The reading arrives the moment it was measured.
    private async Task<RecordReadingResult> RecordAsync(int roomId, DateTimeOffset measuredAt)
    {
        _clock.SetUtcNow(measuredAt);
        await using var context = _database.Context();
        return await new RecordReadingHandler(context, _clock, _writeLock)
            .HandleAsync(new ReadingMessage(roomId, measuredAt, 2.5m), Ct);
    }

    private async Task<IReadOnlyList<StartedAlarm>> CheckAsync()
    {
        await using var context = _database.Context();
        return await new CheckSilenceHandler(context, _clock, _writeLock).HandleAsync(Ct);
    }

    private async Task<Room> RoomAsync(int id)
    {
        await using var context = _database.Context();
        return await context.Rooms.Include(room => room.Alarms).SingleAsync(room => room.Id == id, Ct);
    }
}
