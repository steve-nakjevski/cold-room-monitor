using ColdRoom.Domain;
using Microsoft.EntityFrameworkCore;

namespace ColdRoom.Application.Alarms;

public sealed class ConfirmAlarmHandler(IAppDbContext db, TimeProvider clock, WriteLock writeLock)
{
    /// <returns>Nothing when there is no such alarm.</returns>
    public async Task<Result<AlarmResponse>?> HandleAsync(
        int alarmId, string confirmedBy, string note, CancellationToken cancellationToken)
    {
        // Two confirmations of one alarm wait for each other here, so the second one sees the first.
        using var writing = await writeLock.EnterAsync(cancellationToken);

        var found = await (
            from alarm in db.Alarms
            join room in db.Rooms on alarm.RoomId equals room.Id
            where alarm.Id == alarmId
            select new { Alarm = alarm, RoomName = room.Name }).SingleOrDefaultAsync(cancellationToken);
        if (found is null)
        {
            return null;
        }

        var confirmed = found.Alarm.Confirm(confirmedBy, note, clock.GetUtcNow());
        if (confirmed.Error is { } error)
        {
            return error;
        }

        await db.SaveChangesAsync(cancellationToken);

        return AlarmResponse.From(found.Alarm, found.RoomName);
    }
}
