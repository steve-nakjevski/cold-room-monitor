namespace ColdRoom.Application;

/// <summary>
/// One writer at a time. Recording a reading, the silence check and confirming an alarm each
/// load, decide and save. Two of them at once would decide on what the other is about to change.
/// The server is the only writer, so a lock inside it is enough.
/// </summary>
public sealed class WriteLock
{
    private readonly SemaphoreSlim _one = new(1, 1);

    public async Task<IDisposable> EnterAsync(CancellationToken cancellationToken)
    {
        await _one.WaitAsync(cancellationToken);
        return new Exit(_one);
    }

    private sealed class Exit(SemaphoreSlim one) : IDisposable
    {
        public void Dispose() => one.Release();
    }
}
