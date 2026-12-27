namespace ColdRoom.Domain;

public sealed class Room
{
    private readonly List<Alarm> _alarms = [];

    private Room(int id, string name, decimal lowestAllowed, decimal highestAllowed, DateTimeOffset createdAt)
    {
        Id = id;
        Name = name;
        LowestAllowed = lowestAllowed;
        HighestAllowed = highestAllowed;
        CreatedAt = createdAt;
    }

    public int Id { get; private set; }

    public string Name { get; private set; }

    public decimal LowestAllowed { get; private set; }

    public decimal HighestAllowed { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public decimal? CurrentTemperature { get; private set; }

    public DateTimeOffset? LatestReadingAt { get; private set; }

    public DateTimeOffset? OutsideSince { get; private set; }

    public IReadOnlyCollection<Alarm> Alarms => _alarms;

    public static Result<Room> Create(
        int id, string name, decimal lowestAllowed, decimal highestAllowed, DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return Errors.RoomNameRequired;
        }

        var lowest = Temperature.Round(lowestAllowed);
        var highest = Temperature.Round(highestAllowed);
        if (lowest >= highest)
        {
            return Errors.RoomLimitsOutOfOrder;
        }

        return new Room(id, name.Trim(), lowest, highest, now);
    }

    public Result Record(Reading reading, DateTimeOffset now)
    {
        if (reading.RoomId != Id)
        {
            throw new ArgumentException($"The reading belongs to room {reading.RoomId}, not room {Id}.", nameof(reading));
        }

        if (reading.MeasuredAt - now > AlarmRules.AllowedAhead)
        {
            return Errors.ReadingFromTheFuture;
        }

        // Older than the newest reading, or the same one again. The caller stores it,
        // the room does not change. See docs/decisions/0001-alarm-rules.md.
        if (reading.MeasuredAt <= LatestReadingAt)
        {
            return Result.Success;
        }

        var afterGap = reading.MeasuredAt - LatestReadingAt >= AlarmRules.Silence;

        LatestReadingAt = reading.MeasuredAt;
        CurrentTemperature = reading.Temperature;

        if (IsAllowed(reading.Temperature))
        {
            OutsideSince = null;
            OpenAlarm(AlarmType.Temperature)?.End(reading.MeasuredAt);
        }
        else
        {
            if (OutsideSince is null || afterGap)
            {
                OutsideSince = reading.MeasuredAt;
            }

            if (reading.MeasuredAt - OutsideSince >= AlarmRules.OutsideLimits)
            {
                Start(AlarmType.Temperature, OutsideSince.Value + AlarmRules.OutsideLimits);
            }
        }

        if (now - reading.MeasuredAt < AlarmRules.Silence)
        {
            OpenAlarm(AlarmType.NoData)?.End(now);
        }

        return Result.Success;
    }

    public void CheckSilence(DateTimeOffset now)
    {
        var lastHeard = LatestReadingAt ?? CreatedAt;
        if (now - lastHeard >= AlarmRules.Silence)
        {
            Start(AlarmType.NoData, lastHeard + AlarmRules.Silence);
        }
    }

    private bool IsAllowed(decimal temperature) =>
        temperature >= LowestAllowed && temperature <= HighestAllowed;

    private Alarm? OpenAlarm(AlarmType type) =>
        _alarms.FirstOrDefault(alarm => alarm.Type == type && alarm.IsOpen);

    private void Start(AlarmType type, DateTimeOffset at)
    {
        if (OpenAlarm(type) is null)
        {
            _alarms.Add(new Alarm(Id, type, at));
        }
    }
}
