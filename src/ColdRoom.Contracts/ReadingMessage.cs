namespace ColdRoom.Contracts;

public sealed record ReadingMessage(int RoomId, DateTimeOffset MeasuredAt, decimal Temperature);
