using System.Globalization;
using ColdRoom.Collector.Storage;
using ColdRoom.Contracts;

namespace ColdRoom.Collector.Tests;

public sealed class OutboxTests : IDisposable
{
    private static readonly DateTimeOffset Start = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private readonly TempDatabase _database = new();

    public void Dispose() => _database.Dispose();

    [Fact]
    public async Task A_saved_reading_comes_back_unchanged()
    {
        var outbox = _database.Outbox();
        var reading = new ReadingMessage(9, Start.AddSeconds(10), -18.3m);

        await outbox.AddAsync([reading], Ct);

        Assert.Equal([reading], await outbox.OldestAsync(10, Ct));
    }

    [Fact]
    public async Task A_reading_saved_where_the_decimal_sign_is_a_comma_is_read_the_same_elsewhere()
    {
        var before = CultureInfo.CurrentCulture;
        var reading = new ReadingMessage(9, Start.AddSeconds(10), -18.3m);
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
            await _database.Outbox().AddAsync([reading], Ct);

            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");
            Assert.Equal([reading], await _database.Outbox().OldestAsync(10, Ct));
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }
    }

    [Fact]
    public async Task The_oldest_reading_comes_first_and_the_lower_room_first_within_one_time()
    {
        var outbox = _database.Outbox();
        await outbox.AddAsync([Reading(2, seconds: 20)], Ct);
        await outbox.AddAsync([Reading(2, seconds: 10), Reading(1, seconds: 10)], Ct);
        await outbox.AddAsync([Reading(1, seconds: 30), Reading(1, seconds: 20)], Ct);

        var oldest = await outbox.OldestAsync(10, Ct);

        Assert.Equal(
            [Reading(1, 10), Reading(2, 10), Reading(1, 20), Reading(2, 20), Reading(1, 30)],
            oldest);
    }

    [Fact]
    public async Task A_reading_measured_within_the_same_second_is_ordered_by_its_exact_time()
    {
        var outbox = _database.Outbox();
        var later = new ReadingMessage(1, Start.AddMilliseconds(900), 4.0m);
        var earlier = new ReadingMessage(1, Start.AddMilliseconds(50), 4.0m);
        await outbox.AddAsync([later, earlier], Ct);

        Assert.Equal([earlier, later], await outbox.OldestAsync(10, Ct));
    }

    [Fact]
    public async Task No_more_readings_come_back_than_asked_for()
    {
        var outbox = _database.Outbox();
        await outbox.AddAsync([Reading(1, 30), Reading(1, 10), Reading(1, 20)], Ct);

        Assert.Equal([Reading(1, 10), Reading(1, 20)], await outbox.OldestAsync(2, Ct));
    }

    [Fact]
    public async Task Only_the_given_readings_are_removed()
    {
        var outbox = _database.Outbox();
        await outbox.AddAsync([Reading(1, 10), Reading(2, 10), Reading(1, 20), Reading(2, 20)], Ct);

        await outbox.RemoveAsync([Reading(1, 10), Reading(2, 20)], Ct);

        Assert.Equal([Reading(2, 10), Reading(1, 20)], await outbox.OldestAsync(10, Ct));
    }

    [Fact]
    public async Task The_same_room_and_time_is_stored_once()
    {
        var outbox = _database.Outbox();

        await outbox.AddAsync([Reading(1, 10)], Ct);
        await outbox.AddAsync([Reading(1, 10), Reading(2, 10)], Ct);

        Assert.Equal(2, await outbox.CountAsync(Ct));
    }

    [Fact]
    public async Task The_count_follows_what_is_added_and_removed()
    {
        var outbox = _database.Outbox();
        Assert.Equal(0, await outbox.CountAsync(Ct));

        await outbox.AddAsync([Reading(1, 10), Reading(1, 20), Reading(1, 30)], Ct);
        await outbox.RemoveAsync([Reading(1, 20)], Ct);

        Assert.Equal(2, await outbox.CountAsync(Ct));
    }

    [Fact]
    public async Task Saved_readings_are_still_there_after_a_restart()
    {
        await _database.Outbox().AddAsync([Reading(1, 10), Reading(1, 20)], Ct);

        var afterRestart = _database.Outbox();

        Assert.Equal([Reading(1, 10), Reading(1, 20)], await afterRestart.OldestAsync(10, Ct));
    }

    [Fact]
    public async Task A_file_name_without_a_folder_is_kept_next_to_the_program()
    {
        var name = $"outbox-{Guid.NewGuid():N}.db";
        using var database = new TempDatabase(name);

        await database.Outbox().AddAsync([Reading(1, 10)], Ct);

        Assert.True(File.Exists(Path.Combine(AppContext.BaseDirectory, name)));
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static ReadingMessage Reading(int roomId, int seconds) =>
        new(roomId, Start.AddSeconds(seconds), 4.0m + roomId / 10m);
}
