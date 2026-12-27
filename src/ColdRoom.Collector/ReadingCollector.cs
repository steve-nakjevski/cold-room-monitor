using ColdRoom.Collector.Sensors;
using ColdRoom.Collector.Storage;
using ColdRoom.Contracts;
using Microsoft.Extensions.Options;

namespace ColdRoom.Collector;

public sealed class ReadingCollector(
    ISensorReader sensors,
    Outbox outbox,
    TimeProvider clock,
    IOptions<CollectorOptions> options,
    ILogger<ReadingCollector> logger)
{
    /// <summary>Reads every sensor once and saves the readings. Nothing is sent here.</summary>
    public async Task CollectAsync(CancellationToken cancellationToken)
    {
        var measuredAt = WholeSeconds(clock.GetUtcNow());
        var readings = new List<ReadingMessage>();

        foreach (var sensor in options.Value.Sensors)
        {
            try
            {
                var temperature = await sensors.ReadAsync(sensor.RoomId, cancellationToken);
                readings.Add(new ReadingMessage(
                    sensor.RoomId,
                    measuredAt,
                    Math.Round(temperature, 1, MidpointRounding.AwayFromZero)));
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                logger.LogWarning(
                    exception,
                    "Could not read the sensor of room {RoomId}. This reading is skipped.",
                    sensor.RoomId);
            }
        }

        await outbox.AddAsync(readings, cancellationToken);
    }

    // Room and measured time identify a reading. Whole seconds survive every store on the way unchanged.
    private static DateTimeOffset WholeSeconds(DateTimeOffset time) =>
        new(time.Ticks - time.Ticks % TimeSpan.TicksPerSecond, time.Offset);
}
