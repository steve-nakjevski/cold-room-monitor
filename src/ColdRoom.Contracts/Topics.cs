namespace ColdRoom.Contracts;

public static class Topics
{
    public const string AllReadings = "coldroom/rooms/+/readings";

    public static string Readings(int roomId) => $"coldroom/rooms/{roomId}/readings";
}
