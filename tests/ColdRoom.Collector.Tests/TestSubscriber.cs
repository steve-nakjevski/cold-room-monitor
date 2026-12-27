using System.Collections.Concurrent;
using System.Text.Json;
using ColdRoom.Contracts;
using MQTTnet;
using MQTTnet.Protocol;

namespace ColdRoom.Collector.Tests;

/// <summary>Reads readings from the broker like the server will, and keeps them in the order they arrived.</summary>
public sealed class TestSubscriber : IDisposable
{
    private readonly IMqttClient _client = new MqttClientFactory().CreateMqttClient();
    private readonly ConcurrentQueue<ReadingMessage> _received = new();
    private readonly BrokerFixture _broker;
    private readonly string? _session;

    private TestSubscriber(BrokerFixture broker, string? session)
    {
        _broker = broker;
        _session = session;
        _client.ApplicationMessageReceivedAsync += message =>
        {
            var json = message.ApplicationMessage.ConvertPayloadToString();
            _received.Enqueue(JsonSerializer.Deserialize<ReadingMessage>(json, MessageJson.Options)!);
            return Task.CompletedTask;
        };
    }

    public IReadOnlyList<ReadingMessage> Received => [.. _received];

    /// <summary>
    /// Connects and subscribes to all readings. With a session name the broker keeps the
    /// subscription and collects readings while this reader is away.
    /// </summary>
    public static async Task<TestSubscriber> StartAsync(
        BrokerFixture broker,
        CancellationToken cancellationToken,
        string? session = null)
    {
        var subscriber = new TestSubscriber(broker, session);
        await subscriber.ReturnAsync(cancellationToken);
        await subscriber._client.SubscribeAsync(
            new MqttClientSubscribeOptionsBuilder()
                .WithTopicFilter(Topics.AllReadings, MqttQualityOfServiceLevel.AtLeastOnce)
                .Build(),
            cancellationToken);

        return subscriber;
    }

    public Task CountAsync(int count, CancellationToken cancellationToken) =>
        Poll.UntilAsync(() => Task.FromResult(_received.Count >= count), cancellationToken);

    public Task LeaveAsync(CancellationToken cancellationToken) =>
        _client.DisconnectAsync(
            new MqttClientDisconnectOptionsBuilder()
                .WithSessionExpiryInterval(_session is null ? 0 : uint.MaxValue)
                .Build(),
            cancellationToken);

    public Task ReturnAsync(CancellationToken cancellationToken)
    {
        var options = _broker.Options("server", BrokerFixture.ServerPassword);
        if (_session is not null)
        {
            options = options
                .WithClientId(_session)
                .WithCleanStart(false)
                .WithSessionExpiryInterval(uint.MaxValue);
        }

        return _client.ConnectAsync(options.Build(), cancellationToken);
    }

    /// <summary>Connects once more under the same name with a clean start, so the broker drops the session.</summary>
    public async Task EndSessionAsync(CancellationToken cancellationToken)
    {
        using var last = new MqttClientFactory().CreateMqttClient();
        await last.ConnectAsync(
            _broker.Options("server", BrokerFixture.ServerPassword).WithClientId(_session).WithCleanStart().Build(),
            cancellationToken);
        await last.DisconnectAsync(new MqttClientDisconnectOptionsBuilder().Build(), cancellationToken);
    }

    public void Dispose() => _client.Dispose();
}
