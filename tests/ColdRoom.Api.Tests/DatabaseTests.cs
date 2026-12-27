using ColdRoom.Domain;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace ColdRoom.Api.Tests;

[Collection(ServerCollection.Name)]
public sealed class DatabaseTests(DatabaseFixture fixture)
{
    private static readonly DateTimeOffset Start = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task A_room_comes_back_as_it_was_saved()
    {
        var database = await TestDatabase.CreateAsync(fixture, Ct);
        var room = Room.Create(9, "Frozen vegetables", -23.0m, -18.0m, Start).Value;
        room.Record(new Reading(9, Start.AddSeconds(10), -17.9m), Start.AddSeconds(11));
        await using (var context = database.Context())
        {
            context.Rooms.Add(room);
            await context.SaveChangesAsync(Ct);
        }

        await using var other = database.Context();
        var loaded = await other.Rooms.SingleAsync(Ct);

        Assert.Equal(9, loaded.Id);
        Assert.Equal("Frozen vegetables", loaded.Name);
        Assert.Equal(-23.0m, loaded.LowestAllowed);
        Assert.Equal(-18.0m, loaded.HighestAllowed);
        Assert.Equal(Start, loaded.CreatedAt);
        Assert.Equal(-17.9m, loaded.CurrentTemperature);
        Assert.Equal(Start.AddSeconds(10), loaded.LatestReadingAt);
        Assert.Equal(Start.AddSeconds(10), loaded.OutsideSince);
    }

    [Fact]
    public async Task A_room_comes_back_with_its_alarms()
    {
        var database = await TestDatabase.CreateAsync(fixture, Ct);
        await using (var context = database.Context())
        {
            var room = Room.Create(4, "Fish", -1.0m, 3.0m, Start).Value;
            room.CheckSilence(Start.AddMinutes(6));
            context.Rooms.Add(room);
            await context.SaveChangesAsync(Ct);
        }

        await using var other = database.Context();
        var loaded = await other.Rooms.Include(room => room.Alarms).SingleAsync(Ct);

        var alarm = Assert.Single(loaded.Alarms);
        Assert.True(alarm.Id > 0);
        Assert.Equal(4, alarm.RoomId);
        Assert.Equal(AlarmType.NoData, alarm.Type);
        Assert.Equal(Start.AddMinutes(5), alarm.StartedAt);
        Assert.True(alarm.IsOpen);
    }

    [Fact]
    public async Task A_confirmed_alarm_comes_back_with_its_note()
    {
        var database = await TestDatabase.CreateAsync(fixture, Ct);
        await using (var context = database.Context())
        {
            var room = Room.Create(4, "Fish", -1.0m, 3.0m, Start).Value;
            room.CheckSilence(Start.AddMinutes(6));
            room.Alarms.Single().Confirm("maria@example.com", new string('n', Alarm.MaxNoteLength), Start.AddMinutes(7));
            context.Rooms.Add(room);
            await context.SaveChangesAsync(Ct);
        }

        await using var other = database.Context();
        var alarm = await other.Alarms.SingleAsync(Ct);

        Assert.Equal(Start.AddMinutes(7), alarm.ConfirmedAt);
        Assert.Equal("maria@example.com", alarm.ConfirmedBy);
        Assert.Equal(new string('n', Alarm.MaxNoteLength), alarm.Note);
    }

    [Fact]
    public async Task The_database_refuses_a_second_reading_with_the_same_room_and_measured_time()
    {
        var database = await TestDatabase.CreateAsync(fixture, Ct);
        await SaveRoomAsync(database, 4);
        await using (var context = database.Context())
        {
            context.Readings.Add(new Reading(4, Start, 1.0m));
            await context.SaveChangesAsync(Ct);
        }

        await using var other = database.Context();
        other.Readings.Add(new Reading(4, Start, 1.2m));
        var refused = await Assert.ThrowsAsync<DbUpdateException>(() => other.SaveChangesAsync(Ct));

        Assert.Equal(PostgresErrorCodes.UniqueViolation, Assert.IsType<PostgresException>(refused.InnerException).SqlState);
    }

    [Fact]
    public async Task The_same_measured_time_in_two_rooms_gives_two_readings()
    {
        var database = await TestDatabase.CreateAsync(fixture, Ct);
        await SaveRoomAsync(database, 4);
        await SaveRoomAsync(database, 5);
        await using var context = database.Context();

        context.Readings.Add(new Reading(4, Start, 1.0m));
        context.Readings.Add(new Reading(5, Start, 1.0m));
        await context.SaveChangesAsync(Ct);

        Assert.Equal(2, await context.Readings.CountAsync(Ct));
    }

    [Fact]
    public async Task The_database_refuses_a_reading_of_a_room_that_does_not_exist()
    {
        var database = await TestDatabase.CreateAsync(fixture, Ct);
        await using var context = database.Context();

        context.Readings.Add(new Reading(4, Start, 1.0m));
        var refused = await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync(Ct));

        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, Assert.IsType<PostgresException>(refused.InnerException).SqlState);
    }

    [Fact]
    public async Task The_database_refuses_a_second_open_alarm_of_one_type_for_a_room()
    {
        var database = await TestDatabase.CreateAsync(fixture, Ct);
        await SaveRoomAsync(database, 4);
        await using var context = database.Context();
        await AddAlarmAsync(context, AlarmType.NoData, ended: false);

        var refused = await Assert.ThrowsAsync<PostgresException>(() => AddAlarmAsync(context, AlarmType.NoData, ended: false));

        Assert.Equal(PostgresErrorCodes.UniqueViolation, refused.SqlState);
    }

    [Fact]
    public async Task A_room_can_have_one_open_alarm_of_each_type_next_to_ended_ones()
    {
        var database = await TestDatabase.CreateAsync(fixture, Ct);
        await SaveRoomAsync(database, 4);
        await using var context = database.Context();

        await AddAlarmAsync(context, AlarmType.NoData, ended: true);
        await AddAlarmAsync(context, AlarmType.NoData, ended: true);
        await AddAlarmAsync(context, AlarmType.NoData, ended: false);
        await AddAlarmAsync(context, AlarmType.Temperature, ended: false);

        Assert.Equal(4, await context.Alarms.CountAsync(Ct));
    }

    [Fact]
    public async Task Temperatures_are_stored_with_one_decimal_place()
    {
        var database = await TestDatabase.CreateAsync(fixture, Ct);
        await using var context = database.Context();

        var columns = await context.Database
            .SqlQuery<string>($"""
                SELECT table_name || '.' || column_name || ' ' || numeric_precision || ',' || numeric_scale AS "Value"
                FROM information_schema.columns
                WHERE table_schema = 'public' AND data_type = 'numeric'
                ORDER BY 1
                """)
            .ToListAsync(Ct);

        Assert.Equal(
            [
                "Readings.Temperature 4,1",
                "Rooms.CurrentTemperature 4,1",
                "Rooms.HighestAllowed 4,1",
                "Rooms.LowestAllowed 4,1",
            ],
            columns);
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static async Task SaveRoomAsync(TestDatabase database, int id)
    {
        await using var context = database.Context();
        context.Rooms.Add(Room.Create(id, $"Room {id}", -1.0m, 3.0m, Start).Value);
        await context.SaveChangesAsync(Ct);
    }

    // The rules never start a second open alarm, so the test goes around them.
    private static Task<int> AddAlarmAsync(Infrastructure.AppDbContext context, AlarmType type, bool ended)
    {
        var typeName = type.ToString();
        DateTimeOffset? endedAt = ended ? Start.AddMinutes(9) : null;

        return context.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO "Alarms" ("RoomId", "Type", "StartedAt", "EndedAt")
            VALUES (4, {typeName}, {Start}, {endedAt})
            """,
            Ct);
    }
}
