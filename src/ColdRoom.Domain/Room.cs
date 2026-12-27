namespace ColdRoom.Domain;

public sealed class Room
{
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

        LatestReadingAt = reading.MeasuredAt;
        CurrentTemperature = reading.Temperature;

        return Result.Success;
    }
}
