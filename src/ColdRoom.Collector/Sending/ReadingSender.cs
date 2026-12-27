using System.Text.Json;
using ColdRoom.Collector.Storage;
using ColdRoom.Contracts;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MQTTnet;
using MQTTnet.Formatter;
using MQTTnet.Protocol;

namespace ColdRoom.Collector.Sending;

/// <summary>
/// Sends the saved readings to the broker, oldest first, one at a time.
/// A reading leaves the file only after the broker said it took it for a reader.
/// </summary>
public sealed class ReadingSender(Outbox outbox, IOptions<CollectorOptions> options, ILogger<ReadingSender> logger)
    : IDisposable
{
    private readonly IMqttClient _client = new MqttClientFactory().CreateMqttClient();
    private bool _failing;

    /// <summary>Sends the oldest batch and stops at the first reading the broker does not take.</summary>
    public async Task<SendResult> SendPendingAsync(CancellationToken cancellationToken)
    {
        var batch = await outbox.OldestAsync(options.Value.BatchSize, cancellationToken);
        if (batch.Count == 0)
        {
            return new SendResult(0, false);
        }

        var accepted = new List<ReadingMessage>(batch.Count);
        string? problem;
        Exception? cause = null;
        try
        {
            problem = await SendAsync(batch, accepted, cancellationToken);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            problem = "the broker did not answer";
            cause = exception;
        }

        if (accepted.Count > 0)
        {
            await outbox.RemoveAsync(accepted, cancellationToken);
        }

        LogChange(problem, cause);
        return new SendResult(accepted.Count, problem is not null);
    }

    public void Dispose() => _client.Dispose();

    private async Task<string?> SendAsync(
        IReadOnlyList<ReadingMessage> batch,
        List<ReadingMessage> accepted,
        CancellationToken cancellationToken)
    {
        if (!_client.IsConnected)
        {
            var login = await _client.ConnectAsync(ClientOptions(), cancellationToken);
            if (login.ResultCode != MqttClientConnectResultCode.Success)
            {
                return $"the broker refused the login ({login.ResultCode})";
            }
        }

        foreach (var reading in batch)
        {
            var message = new MqttApplicationMessageBuilder()
                .WithTopic(Topics.Readings(reading.RoomId))
                .WithPayload(JsonSerializer.Serialize(reading, MessageJson.Options))
                .WithQualityOfServiceLevel(MqttQualityOfServiceLevel.AtLeastOnce)
                .Build();

            // The next reading goes out only after the broker answered this one, so the order is kept.
            var answer = await _client.PublishAsync(message, cancellationToken);

            // "No matching subscribers" counts as success in MQTT, but the broker has thrown the reading away.
            if (answer.ReasonCode == MqttClientPublishReasonCode.NoMatchingSubscribers)
            {
                return "the broker has no reader for the readings yet";
            }

            if (answer.ReasonCode != MqttClientPublishReasonCode.Success)
            {
                return $"the broker refused a reading ({answer.ReasonCode})";
            }

            accepted.Add(reading);
        }

        return null;
    }

    private MqttClientOptions ClientOptions()
    {
        var broker = options.Value.Broker;

        // Only MQTT 5 says in its answer that a reading was refused. With 3.1.1 a refused reading looks accepted.
        return new MqttClientOptionsBuilder()
            .WithTcpServer(broker.Host, broker.Port)
            .WithCredentials(broker.Username, broker.Password)
            .WithClientId(broker.ClientId)
            .WithProtocolVersion(MqttProtocolVersion.V500)
            .WithCleanStart()
            .WithTimeout(broker.Timeout)
            .Build();
    }

    private void LogChange(string? problem, Exception? cause)
    {
        if (problem is not null && !_failing)
        {
            logger.LogWarning(cause, "Sending stopped: {Problem}. The readings stay saved and are tried again.", problem);
        }
        else if (problem is null && _failing)
        {
            logger.LogInformation("Sending works again.");
        }

        _failing = problem is not null;
    }
}
