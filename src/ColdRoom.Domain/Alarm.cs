namespace ColdRoom.Domain;

public sealed class Alarm
{
    public const int MaxNoteLength = 500;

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

    public DateTimeOffset? ConfirmedAt { get; private set; }

    public string? ConfirmedBy { get; private set; }

    public string? Note { get; private set; }

    public bool IsOpen => EndedAt is null;

    // Closed alarms leave the list of alarms that still need attention.
    public bool IsClosed => EndedAt is not null && ConfirmedAt is not null;

    public Result Confirm(string confirmedBy, string note, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(confirmedBy);

        if (ConfirmedAt is not null)
        {
            return Errors.AlarmAlreadyConfirmed;
        }

        if (string.IsNullOrWhiteSpace(note))
        {
            return Errors.AlarmNoteRequired;
        }

        var trimmed = note.Trim();
        if (trimmed.Length > MaxNoteLength)
        {
            return Errors.AlarmNoteTooLong;
        }

        ConfirmedAt = now;
        ConfirmedBy = confirmedBy.Trim();
        Note = trimmed;
        return Result.Success;
    }

    internal void End(DateTimeOffset at) => EndedAt = at;
}
