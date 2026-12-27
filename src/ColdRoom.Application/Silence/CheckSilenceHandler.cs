using Microsoft.EntityFrameworkCore;

namespace ColdRoom.Application.Silence;

public sealed record StartedAlarm(int RoomId, int AlarmId);

/// <summary>Starts the no data alarm of every room that went quiet. Readings end these alarms.</summary>
public sealed class CheckSilenceHandler(IAppDbContext db, TimeProvider clock, WriteLock writeLock)
{
    public async Task<IReadOnlyList<StartedAlarm>> HandleAsync(CancellationToken cancellationToken)
    {
        using var writing = await writeLock.EnterAsync(cancellationToken);

        var rooms = await db.Rooms
            .Include(room => room.Alarms.Where(alarm => alarm.EndedAt == null))
            .ToListAsync(cancellationToken);
        var openBefore = rooms.SelectMany(room => room.Alarms).ToHashSet();

        var now = clock.GetUtcNow();
        foreach (var room in rooms)
        {
            room.CheckSilence(now);
        }

        await db.SaveChangesAsync(cancellationToken);

        return
        [
            .. from room in rooms
               from alarm in room.Alarms
               where !openBefore.Contains(alarm)
               select new StartedAlarm(room.Id, alarm.Id),
        ];
    }
}
