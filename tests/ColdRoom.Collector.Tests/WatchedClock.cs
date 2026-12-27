using Microsoft.Extensions.Time.Testing;

namespace ColdRoom.Collector.Tests;

/// <summary>
/// A clock the test moves by hand. A loop starts on its own thread, so the test
/// waits here until the loop has set its timer before it moves the clock.
/// </summary>
public sealed class WatchedClock(DateTimeOffset start) : FakeTimeProvider(start)
{
    private readonly SemaphoreSlim _timers = new(0);

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        var timer = base.CreateTimer(callback, state, dueTime, period);
        _timers.Release();
        return timer;
    }

    public async Task NextTimerAsync(CancellationToken cancellationToken) =>
        Assert.True(await _timers.WaitAsync(TimeSpan.FromSeconds(20), cancellationToken), "No timer was set in time.");
}
