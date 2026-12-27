using Microsoft.Extensions.Options;

namespace ColdRoom.Collector.Sending;

/// <summary>
/// Keeps sending while readings wait. It pauses when the file is empty,
/// and a little longer after the broker did not take a reading.
/// </summary>
public sealed class SendLoop(
    ReadingSender sender,
    TimeProvider clock,
    IOptions<CollectorOptions> options) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            var result = await sender.SendPendingAsync(stoppingToken);

            if (result.Failed)
            {
                await Task.Delay(options.Value.RetryDelay, clock, stoppingToken);
            }
            else if (result.Sent < options.Value.BatchSize)
            {
                await Task.Delay(options.Value.IdleDelay, clock, stoppingToken);
            }
        }
    }
}
