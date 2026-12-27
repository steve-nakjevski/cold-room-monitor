using ColdRoom.Application;
using ColdRoom.Application.Alarms;
using ColdRoom.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;

namespace ColdRoom.Api.Tests;

[Collection(ServerCollection.Name)]
public sealed class ConfirmAlarmTests(DatabaseFixture fixture) : IAsyncLifetime
{
    private const int Dairy = 1;
    private static readonly DateTimeOffset Start = new(2026, 3, 1, 8, 0, 0, TimeSpan.Zero);

    private readonly FakeTimeProvider _clock = new(Start.AddMinutes(30));
    private readonly WriteLock _writeLock = new();
    private TestDatabase _database = null!;
    private int _alarmId;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        _database = await TestDatabase.CreateAsync(fixture, Ct);
        await using var context = _database.Context();
        var room = Room.Create(Dairy, "Dairy", 2.0m, 6.0m, Start).Value;
        foreach (var minute in new[] { 0, 4, 8, 10 })
        {
            room.Record(new Reading(Dairy, Start.AddMinutes(minute), 7.0m), Start.AddMinutes(minute));
        }

        context.Rooms.Add(room);
        await context.SaveChangesAsync(Ct);
        _alarmId = Assert.Single(room.Alarms).Id;
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task A_confirmation_is_stored_with_the_name_the_time_and_the_note()
    {
        await using var context = _database.Context();

        var result = await new ConfirmAlarmHandler(context, _clock, _writeLock)
            .HandleAsync(_alarmId, "maria@example.com", "Door was open. I closed it.", Ct);

        Assert.True(result!.IsSuccess);
        Assert.Equal(
            new AlarmResponse(
                _alarmId,
                Dairy,
                "Dairy",
                AlarmType.Temperature,
                Start.AddMinutes(10),
                null,
                Start.AddMinutes(30),
                "maria@example.com",
                "Door was open. I closed it."),
            result.Value);
        var stored = await StoredAsync();
        Assert.Equal(
            (Start.AddMinutes(30), "maria@example.com", "Door was open. I closed it."),
            (stored.ConfirmedAt, stored.ConfirmedBy, stored.Note));
    }

    [Fact]
    public async Task When_two_confirmations_arrive_together_the_second_waits_and_only_the_first_is_kept()
    {
        await using var gated = _database.GatedContext();
        var first = new ConfirmAlarmHandler(gated, _clock, _writeLock)
            .HandleAsync(_alarmId, "maria@example.com", "The first note", Ct);
        await gated.SavingAsync(Ct);

        await using var context = _database.Context();
        var second = new ConfirmAlarmHandler(context, _clock, _writeLock)
            .HandleAsync(_alarmId, "jonas@example.com", "The second note", Ct);
        await Task.WhenAny(second, Task.Delay(TimeSpan.FromSeconds(1), Ct));
        Assert.False(second.IsCompleted, "The second confirmation was handled while the first was still saving.");
        gated.Open();

        Assert.True((await first)!.IsSuccess);
        Assert.Equal(Errors.AlarmAlreadyConfirmed, (await second)!.Error);
        var stored = await StoredAsync();
        Assert.Equal(("maria@example.com", "The first note"), (stored.ConfirmedBy, stored.Note));
    }

    [Fact]
    public async Task An_alarm_that_does_not_exist_gives_nothing()
    {
        await using var context = _database.Context();

        var result = await new ConfirmAlarmHandler(context, _clock, _writeLock)
            .HandleAsync(_alarmId + 1, "maria@example.com", "A note", Ct);

        Assert.Null(result);
    }

    private async Task<Alarm> StoredAsync()
    {
        await using var context = _database.Context();
        return await context.Alarms.SingleAsync(alarm => alarm.Id == _alarmId, Ct);
    }
}
