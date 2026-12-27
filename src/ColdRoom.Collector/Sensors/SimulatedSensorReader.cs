using Microsoft.Extensions.Options;

namespace ColdRoom.Collector.Sensors;

public sealed class SimulatedSensorReader : ISensorReader
{
    // Each reading keeps 90% of the drift and adds at most 0.1 to it.
    // So the drift never grows past 1.0 and a room stays near its own temperature.
    private const decimal Kept = 0.9m;
    private const decimal LargestStep = 0.1m;

    private readonly Dictionary<int, Sensor> _sensors;

    public SimulatedSensorReader(IOptions<CollectorOptions> options)
    {
        _sensors = options.Value.Sensors.ToDictionary(
            sensor => sensor.RoomId,
            sensor => new Sensor(sensor.Around, new Random(options.Value.Seed + sensor.RoomId)));
    }

    public Task<decimal> ReadAsync(int roomId, CancellationToken cancellationToken)
    {
        if (!_sensors.TryGetValue(roomId, out var sensor))
        {
            throw new InvalidOperationException($"Room {roomId} has no sensor.");
        }

        var step = ((decimal)sensor.Random.NextDouble() * 2 - 1) * LargestStep;
        sensor.Drift = sensor.Drift * Kept + step;

        return Task.FromResult(Math.Round(sensor.Around + sensor.Drift, 1, MidpointRounding.AwayFromZero));
    }

    private sealed class Sensor(decimal around, Random random)
    {
        public decimal Around { get; } = around;

        public Random Random { get; } = random;

        public decimal Drift { get; set; }
    }
}
