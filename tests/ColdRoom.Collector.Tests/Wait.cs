namespace ColdRoom.Collector.Tests;

public static class Wait
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(20);

    public static async Task UntilAsync(Func<Task<bool>> condition, CancellationToken cancellationToken)
    {
        var started = DateTime.UtcNow;
        while (!await condition())
        {
            Assert.True(DateTime.UtcNow - started < Limit, "The expected state was not reached in time.");
            await Task.Delay(20, cancellationToken);
        }
    }
}
