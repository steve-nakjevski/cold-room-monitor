using Microsoft.Extensions.Options;

namespace ColdRoom.Collector.Sensors;

public sealed class SimulatedSensorReader : ISensorReader
{
    // Each reading keeps 90% of the drift and adds at most 0.1 to it.
    // So the drift never grows past 1.0 and a room stays near its own temperature.
    private const decimal Kept = 0.9m;
    private const decimal LargestStep = 0.1m;

    private readonly IOptionsMonitor<CollectorOptions> _options;
    private readonly Dictionary<int, Sensor> _sensors;

    public SimulatedSensorReader(IOptionsMonitor<CollectorOptions> options)
    {
        _options = options;
        var settings = options.CurrentValue;
        _sensors = settings.Sensors.ToDictionary(
            sensor => sensor.RoomId,
            sensor => new Sensor(sensor.Around, new Random(settings.Seed + sensor.RoomId)));
    }

    public Task<decimal> ReadAsync(int roomId, CancellationToken cancellationToken)
    {
        if (!_sensors.TryGetValue(roomId, out var sensor))
        {
            throw new InvalidOperationException($"Room {roomId} has no sensor.");
        }

        var step = ((decimal)sensor.Random.NextDouble() * 2 - 1) * LargestStep;
        sensor.Drift = sensor.Drift * Kept + step;

        // The warm room is read from the settings each time, so it can be changed while the collector runs.
        var settings = _options.CurrentValue;
        var extra = settings.WarmRoomId == roomId ? settings.WarmBy : 0;

        return Task.FromResult(Math.Round(sensor.Around + sensor.Drift + extra, 1, MidpointRounding.AwayFromZero));
    }

    private sealed class Sensor(decimal around, Random random)
    {
        public decimal Around { get; } = around;

        public Random Random { get; } = random;

        public decimal Drift { get; set; }
    }
}
