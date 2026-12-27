using Microsoft.AspNetCore.SignalR;

namespace ColdRoom.Api.Live;

/// <summary>Tells the open pages what changed. It is called after the change is saved.</summary>
public sealed class LiveUpdates(IHubContext<LiveHub> hub, ILogger<LiveUpdates> logger)
{
    public Task RoomChangedAsync(int roomId, CancellationToken cancellationToken) =>
        SendAsync(LiveHub.RoomChanged, roomId, cancellationToken);

    public Task AlarmChangedAsync(int alarmId, CancellationToken cancellationToken) =>
        SendAsync(LiveHub.AlarmChanged, alarmId, cancellationToken);

    private async Task SendAsync(string message, int id, CancellationToken cancellationToken)
    {
        try
        {
            await hub.Clients.All.SendAsync(message, id, cancellationToken);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            // The change is saved. A page that was not told shows it the next time it reads.
            logger.LogWarning(exception, "Telling the pages {Message} {Id} failed.", message, id);
        }
    }
}
