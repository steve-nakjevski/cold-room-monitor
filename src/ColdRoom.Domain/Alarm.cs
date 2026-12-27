namespace ColdRoom.Domain;

public sealed class Alarm
{
    internal Alarm(int roomId, AlarmType type, DateTimeOffset startedAt)
    {
        RoomId = roomId;
        Type = type;
        StartedAt = startedAt;
    }

    public int Id { get; private set; }

    public int RoomId { get; private set; }

    public AlarmType Type { get; private set; }

    public DateTimeOffset StartedAt { get; private set; }

    public DateTimeOffset? EndedAt { get; private set; }

    public bool IsOpen => EndedAt is null;

    internal void End(DateTimeOffset at) => EndedAt = at;
}
