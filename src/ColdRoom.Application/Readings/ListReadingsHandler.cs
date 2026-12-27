using Microsoft.EntityFrameworkCore;

namespace ColdRoom.Application.Readings;

public sealed record ReadingResponse(DateTimeOffset MeasuredAt, decimal Temperature);

public sealed class ListReadingsHandler(IAppDbContext db, TimeProvider clock)
{
    public static readonly TimeSpan Shown = TimeSpan.FromHours(24);

    /// <summary>The readings of the last 24 hours, oldest first. Null when the room does not exist.</summary>
    public async Task<IReadOnlyList<ReadingResponse>?> HandleAsync(int roomId, CancellationToken cancellationToken)
    {
        if (!await db.Rooms.AnyAsync(room => room.Id == roomId, cancellationToken))
        {
            return null;
        }

        var from = clock.GetUtcNow() - Shown;
        return await db.Readings
            .AsNoTracking()
            .Where(reading => reading.RoomId == roomId && reading.MeasuredAt >= from)
            .OrderBy(reading => reading.MeasuredAt)
            .Select(reading => new ReadingResponse(reading.MeasuredAt, reading.Temperature))
            .ToListAsync(cancellationToken);
    }
}
