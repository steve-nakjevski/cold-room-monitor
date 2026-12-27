using Microsoft.AspNetCore.SignalR;

namespace ColdRoom.Api.Live;

/// <summary>
/// The open pages listen here. A message only names what changed, and the page then reads the
/// new state like any other page does. The pages send nothing.
/// </summary>
public sealed class LiveHub : Hub
{
    public const string Path = "/hubs/live";
    public const string RoomChanged = "roomChanged";
    public const string AlarmChanged = "alarmChanged";
}
