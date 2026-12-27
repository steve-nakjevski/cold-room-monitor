using ColdRoom.Collector.Sensors;

namespace ColdRoom.Collector.Tests;

/// <summary>Reads the room number as the temperature, and fails for the rooms it is told to.</summary>
public sealed class FakeSensorReader : ISensorReader
{
    public HashSet<int> BrokenRooms { get; } = [];

    public decimal Extra { get; set; }

    public Task<decimal> ReadAsync(int roomId, CancellationToken cancellationToken) =>
        BrokenRooms.Contains(roomId)
            ? throw new IOException($"Sensor {roomId} does not answer.")
            : Task.FromResult(roomId + Extra);
}
