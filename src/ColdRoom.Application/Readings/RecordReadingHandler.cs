using ColdRoom.Contracts;
using ColdRoom.Domain;
using Microsoft.EntityFrameworkCore;

namespace ColdRoom.Application.Readings;

public enum RecordReadingOutcome
{
    Stored,
    AlreadyStored,
    UnknownRoom,
    OutOfRange,
    FromTheFuture,
}

/// <param name="Outcome">Everything but <see cref="RecordReadingOutcome.Stored"/> left the database as it was.</param>
/// <param name="ChangedAlarmIds">The alarms this reading started or ended.</param>
public sealed record RecordReadingResult(RecordReadingOutcome Outcome, IReadOnlyList<int> ChangedAlarmIds)
{
    public static RecordReadingResult Skipped(RecordReadingOutcome outcome) => new(outcome, []);
}

public sealed class RecordReadingHandler(IAppDbContext db, TimeProvider clock, WriteLock writeLock)
{
    // No sensor in a food warehouse reads outside this. The column holds it with room to spare.
    public const decimal LowestTemperature = -100m;
    public const decimal HighestTemperature = 100m;

    public async Task<RecordReadingResult> HandleAsync(ReadingMessage message, CancellationToken cancellationToken)
    {
        if (message.Temperature is < LowestTemperature or > HighestTemperature)
        {
            return RecordReadingResult.Skipped(RecordReadingOutcome.OutOfRange);
        }

        var reading = new Reading(message.RoomId, ToMicroseconds(message.MeasuredAt), message.Temperature);

        using var writing = await writeLock.EnterAsync(cancellationToken);

        var room = await db.Rooms
            .Include(room => room.Alarms.Where(alarm => alarm.EndedAt == null))
            .SingleOrDefaultAsync(room => room.Id == reading.RoomId, cancellationToken);
        if (room is null)
        {
            return RecordReadingResult.Skipped(RecordReadingOutcome.UnknownRoom);
        }

        // A reading newer than the room's newest cannot be stored yet. Any other one may be a repeat.
        if (reading.MeasuredAt <= room.LatestReadingAt && await IsStoredAsync(reading, cancellationToken))
        {
            return RecordReadingResult.Skipped(RecordReadingOutcome.AlreadyStored);
        }

        var openBefore = room.Alarms.ToList();
        if (!room.Record(reading, clock.GetUtcNow()).IsSuccess)
        {
            return RecordReadingResult.Skipped(RecordReadingOutcome.FromTheFuture);
        }

        db.Readings.Add(reading);
        await db.SaveChangesAsync(cancellationToken);

        var changed = room.Alarms
            .Where(alarm => !alarm.IsOpen || !openBefore.Contains(alarm))
            .Select(alarm => alarm.Id)
            .ToList();
        return new RecordReadingResult(RecordReadingOutcome.Stored, changed);
    }

    // PostgreSQL keeps microseconds. Cut here, the same reading has the same key when it comes again.
    private static DateTimeOffset ToMicroseconds(DateTimeOffset time) =>
        time.AddTicks(-(time.Ticks % TimeSpan.TicksPerMicrosecond));

    private Task<bool> IsStoredAsync(Reading reading, CancellationToken cancellationToken) =>
        db.Readings.AnyAsync(
            stored => stored.RoomId == reading.RoomId && stored.MeasuredAt == reading.MeasuredAt,
            cancellationToken);
}
