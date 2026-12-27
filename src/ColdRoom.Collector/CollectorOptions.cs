namespace ColdRoom.Collector;

public sealed class CollectorOptions
{
    public const string SectionName = "Collector";

    public TimeSpan Interval { get; set; } = TimeSpan.FromSeconds(10);

    public string DatabasePath { get; set; } = "collector.db";

    public int Seed { get; set; } = 1;

    public List<SensorOptions> Sensors { get; set; } = [];
}

public sealed class SensorOptions
{
    public int RoomId { get; set; }

    public decimal Around { get; set; }
}
