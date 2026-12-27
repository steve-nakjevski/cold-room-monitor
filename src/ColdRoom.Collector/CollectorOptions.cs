namespace ColdRoom.Collector;

public sealed class CollectorOptions
{
    public const string SectionName = "Collector";

    public TimeSpan Interval { get; set; } = TimeSpan.FromSeconds(10);

    public string DatabasePath { get; set; } = "collector.db";

    public int BatchSize { get; set; } = 100;

    public TimeSpan RetryDelay { get; set; } = TimeSpan.FromSeconds(5);

    public TimeSpan IdleDelay { get; set; } = TimeSpan.FromSeconds(1);

    public BrokerOptions Broker { get; set; } = new();

    public int Seed { get; set; } = 1;

    public List<SensorOptions> Sensors { get; set; } = [];

    /// <summary>The room whose sensor reads too warm, for the demo. Empty means no room.</summary>
    public int? WarmRoomId { get; set; }

    public decimal WarmBy { get; set; } = 8.0m;
}

public sealed class BrokerOptions
{
    public string Host { get; set; } = "127.0.0.1";

    public int Port { get; set; } = 1883;

    public string Username { get; set; } = "collector";

    public string Password { get; set; } = "";

    public string ClientId { get; set; } = "coldroom-collector";

    public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(10);
}

public sealed class SensorOptions
{
    public int RoomId { get; set; }

    public decimal Around { get; set; }
}
