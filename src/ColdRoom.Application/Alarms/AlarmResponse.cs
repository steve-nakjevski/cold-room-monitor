using ColdRoom.Domain;

namespace ColdRoom.Application.Alarms;

public sealed record AlarmResponse(
    int Id,
    int RoomId,
    string RoomName,
    AlarmType Type,
    DateTimeOffset StartedAt,
    DateTimeOffset? EndedAt,
    DateTimeOffset? ConfirmedAt,
    string? ConfirmedBy,
    string? Note)
{
    internal static AlarmResponse From(Alarm alarm, string roomName) =>
        new(
            alarm.Id,
            alarm.RoomId,
            roomName,
            alarm.Type,
            alarm.StartedAt,
            alarm.EndedAt,
            alarm.ConfirmedAt,
            alarm.ConfirmedBy,
            alarm.Note);
}
