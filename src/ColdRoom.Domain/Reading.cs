namespace ColdRoom.Domain;

public sealed class Reading
{
    public Reading(int roomId, DateTimeOffset measuredAt, decimal temperature)
    {
        RoomId = roomId;
        MeasuredAt = measuredAt.ToUniversalTime();
        Temperature = Domain.Temperature.Round(temperature);
    }

    public int RoomId { get; private set; }

    public DateTimeOffset MeasuredAt { get; private set; }

    public decimal Temperature { get; private set; }
}
