using System.Text.Json;
using ColdRoom.Contracts;
using MQTTnet;
using MQTTnet.Protocol;

namespace ColdRoom.Api.Tests;

/// <summary>Sends to the broker with the collector's login, also messages the collector would never send.</summary>
public sealed class TestPublisher(BrokerFixture broker) : IAsyncDisposable
{
    private readonly IMqttClient _client = new MqttClientFactory().CreateMqttClient();

    /// <summary>Sends once and returns what the broker answered.</summary>
    public async Task<MqttClientPublishReasonCode> PublishAsync(
        string topic, string payload, CancellationToken cancellationToken)
    {
        if (!_client.IsConnected)
        {
            await _client.ConnectAsync(
                broker.Options("collector", BrokerFixture.CollectorPassword).Build(), cancellationToken);
        }

        var message = new MqttApplicationMessageBuilder()
            .WithTopic(topic)
            .WithPayload(payload)
            .WithQualityOfServiceLevel(MqttQualityOfServiceLevel.AtLeastOnce)
            .Build();

        return (await _client.PublishAsync(message, cancellationToken)).ReasonCode;
    }

    public Task<MqttClientPublishReasonCode> PublishAsync(ReadingMessage reading, CancellationToken cancellationToken) =>
        PublishAsync(Topics.Readings(reading.RoomId), Json(reading), cancellationToken);

    /// <summary>Sends until the broker has a reader for the reading, like the collector does.</summary>
    public Task SendAsync(ReadingMessage reading, CancellationToken cancellationToken) =>
        Poll.UntilAsync(
            async () => await PublishAsync(reading, cancellationToken) == MqttClientPublishReasonCode.Success,
            cancellationToken);

    public static string Json(ReadingMessage reading) => JsonSerializer.Serialize(reading, MessageJson.Options);

    public async ValueTask DisposeAsync()
    {
        if (_client.IsConnected)
        {
            await _client.DisconnectAsync();
        }

        _client.Dispose();
    }
}
