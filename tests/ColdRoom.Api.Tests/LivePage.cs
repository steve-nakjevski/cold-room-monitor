using System.Collections.Concurrent;
using Microsoft.AspNetCore.SignalR.Client;

namespace ColdRoom.Api.Tests;

/// <summary>An open page of the web app: it keeps what the server told it, in the order it came.</summary>
public sealed class LivePage : IAsyncDisposable
{
    private readonly HubConnection _connection;
    private readonly ConcurrentQueue<int> _rooms = new();
    private readonly ConcurrentQueue<int> _alarms = new();

    public LivePage(HubConnection connection)
    {
        _connection = connection;
        connection.On<int>("roomChanged", _rooms.Enqueue);
        connection.On<int>("alarmChanged", _alarms.Enqueue);
    }

    public IReadOnlyList<int> Rooms => [.. _rooms];

    public IReadOnlyList<int> Alarms => [.. _alarms];

    public Task RoomsAsync(int count, CancellationToken cancellationToken) =>
        Poll.UntilAsync(() => Task.FromResult(_rooms.Count >= count), cancellationToken);

    public Task AlarmsAsync(int count, CancellationToken cancellationToken) =>
        Poll.UntilAsync(() => Task.FromResult(_alarms.Count >= count), cancellationToken);

    public ValueTask DisposeAsync() => _connection.DisposeAsync();
}
