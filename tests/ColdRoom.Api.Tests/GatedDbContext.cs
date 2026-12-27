using ColdRoom.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace ColdRoom.Api.Tests;

/// <summary>
/// Stops in the middle of its save until the test lets it go on, so a test can start
/// a second writer at exactly that moment.
/// </summary>
public sealed class GatedDbContext(DbContextOptions<AppDbContext> options) : AppDbContext(options)
{
    private readonly TaskCompletionSource _saving = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource _open = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public Task SavingAsync(CancellationToken cancellationToken) =>
        _saving.Task.WaitAsync(TimeSpan.FromSeconds(20), cancellationToken);

    public void Open() => _open.TrySetResult();

    public override async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        _saving.TrySetResult();
        await _open.Task.WaitAsync(cancellationToken);
        return await base.SaveChangesAsync(cancellationToken);
    }
}
