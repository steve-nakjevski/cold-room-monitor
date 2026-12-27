using Microsoft.Extensions.Options;

namespace ColdRoom.Collector;

public sealed class CollectLoop(
    ReadingCollector collector,
    TimeProvider clock,
    IOptions<CollectorOptions> options) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(options.Value.Interval, clock);

        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            await collector.CollectAsync(stoppingToken);
        }
    }
}
