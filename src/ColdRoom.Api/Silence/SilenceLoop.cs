using ColdRoom.Api.Live;
using ColdRoom.Application.Silence;
using ColdRoom.Domain;

namespace ColdRoom.Api.Silence;

/// <summary>
/// Looks for rooms that went quiet, every 10 seconds. The first look comes 5 minutes after the start:
/// by then the readings that waited at the broker are stored, and a room that is still quiet really is.
/// </summary>
public sealed class SilenceLoop(
    IServiceScopeFactory scopes,
    LiveUpdates live,
    TimeProvider clock,
    ILogger<SilenceLoop> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(10);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Delay(AlarmRules.Silence, clock, stoppingToken);

        using var timer = new PeriodicTimer(Interval, clock);
        do
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var started = await scope.ServiceProvider
                    .GetRequiredService<CheckSilenceHandler>()
                    .HandleAsync(stoppingToken);
                foreach (var alarm in started)
                {
                    await live.RoomChangedAsync(alarm.RoomId, stoppingToken);
                    await live.AlarmChangedAsync(alarm.AlarmId, stoppingToken);
                }
            }
            catch (Exception) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "The check for quiet rooms failed. It runs again in {Interval}.", Interval);
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
