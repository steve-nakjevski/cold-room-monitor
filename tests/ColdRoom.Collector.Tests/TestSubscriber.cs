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

    private TestSubscriber()
    {
        _client.ApplicationMessageReceivedAsync += message =>
        {
            var json = message.ApplicationMessage.ConvertPayloadToString();
            _received.Enqueue(JsonSerializer.Deserialize<ReadingMessage>(json, MessageJson.Options)!);
            return Task.CompletedTask;
        };
    }

    public IReadOnlyList<ReadingMessage> Received => [.. _received];

    public static async Task<TestSubscriber> StartAsync(BrokerFixture broker, CancellationToken cancellationToken)
    {
        var subscriber = new TestSubscriber();
        await subscriber._client.ConnectAsync(
            broker.Options("server", BrokerFixture.ServerPassword).Build(),
            cancellationToken);
        await subscriber._client.SubscribeAsync(
            new MqttClientSubscribeOptionsBuilder()
                .WithTopicFilter(Topics.AllReadings, MqttQualityOfServiceLevel.AtLeastOnce)
                .Build(),
            cancellationToken);

        return subscriber;
    }

    public Task CountAsync(int count, CancellationToken cancellationToken) =>
        Poll.UntilAsync(() => Task.FromResult(_received.Count >= count), cancellationToken);

    public void Dispose() => _client.Dispose();
}
