using Microsoft.EntityFrameworkCore;

namespace ColdRoom.Application.Alarms;

public sealed class ListAlarmsHandler(IAppDbContext db)
{
    public const int MostClosed = 100;

    /// <summary>
    /// The alarms that still need attention, or the newest closed ones. An alarm is closed
    /// when it has ended and is confirmed.
    /// </summary>
    public async Task<IReadOnlyList<AlarmResponse>> HandleAsync(bool closed, CancellationToken cancellationToken)
    {
        var alarms =
            from alarm in db.Alarms.AsNoTracking()
            join room in db.Rooms on alarm.RoomId equals room.Id
            where (alarm.EndedAt != null && alarm.ConfirmedAt != null) == closed
            orderby alarm.StartedAt descending, alarm.Id descending
            select new AlarmResponse(
                alarm.Id,
                alarm.RoomId,
                room.Name,
                alarm.Type,
                alarm.StartedAt,
                alarm.EndedAt,
                alarm.ConfirmedAt,
                alarm.ConfirmedBy,
                alarm.Note);

        return await (closed ? alarms.Take(MostClosed) : alarms).ToListAsync(cancellationToken);
    }
}
