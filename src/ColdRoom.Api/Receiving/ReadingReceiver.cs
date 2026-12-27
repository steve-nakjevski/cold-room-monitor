using System.Text.Json;
using ColdRoom.Api.Live;
using ColdRoom.Application.Readings;
using ColdRoom.Contracts;
using Microsoft.Extensions.Options;
using MQTTnet;
using MQTTnet.Formatter;
using MQTTnet.Protocol;

namespace ColdRoom.Api.Receiving;

/// <summary>
/// Reads the readings from the broker, one at a time, in the order the broker sends them.
/// A reading is confirmed to the broker only after it is saved, so the broker sends it again
/// when the save failed or the server stopped in between. The open pages are told last.
/// </summary>
public sealed class ReadingReceiver(
    IServiceScopeFactory scopes,
    IOptions<BrokerOptions> options,
    LiveUpdates live,
    TimeProvider clock,
    ILogger<ReadingReceiver> logger) : BackgroundService
{
    private readonly MqttClientFactory _factory = new();
    private bool _failing;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            Exception problem;
            try
            {
                problem = await ReceiveAsync(stoppingToken);
            }
            catch (Exception) when (stoppingToken.IsCancellationRequested)
            {
                // The MQTT client reports a stop in the middle of its login as a failed login.
                return;
            }
            catch (Exception exception)
            {
                problem = exception;
            }

            LogStopped(problem);
            await Task.Delay(options.Value.RetryDelay, clock, stoppingToken);
        }
    }

    /// <summary>Connects and takes readings until something fails. Returns what failed.</summary>
    private async Task<Exception> ReceiveAsync(CancellationToken stoppingToken)
    {
        var stopped = new TaskCompletionSource<Exception>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var client = _factory.CreateMqttClient();

        client.ApplicationMessageReceivedAsync += async received =>
        {
            received.AutoAcknowledge = false;

            // After a failed save nothing more is taken on this connection, or the order would break.
            if (stopped.Task.IsCompleted)
            {
                return;
            }

            try
            {
                var stored = await HandleAsync(received.ApplicationMessage, stoppingToken);
                await received.AcknowledgeAsync(stoppingToken);
                LogWorking();
                if (stored is not null)
                {
                    await TellAsync(stored, stoppingToken);
                }
            }
            catch (Exception exception)
            {
                stopped.TrySetResult(exception);
            }
        };
        client.DisconnectedAsync += _ =>
        {
            stopped.TrySetResult(new IOException("The connection to the broker was lost."));
            return Task.CompletedTask;
        };

        try
        {
            var login = await client.ConnectAsync(ClientOptions(), stoppingToken);
            if (login.ResultCode != MqttClientConnectResultCode.Success)
            {
                return new IOException($"The broker refused the login ({login.ResultCode}).");
            }

            // After every connect, so a broker that lost its data knows the subscription again.
            var subscription = await client.SubscribeAsync(
                new MqttClientSubscribeOptionsBuilder()
                    .WithTopicFilter(Topics.AllReadings, MqttQualityOfServiceLevel.AtLeastOnce)
                    .Build(),
                stoppingToken);
            if (subscription.Items.Any(item => item.ResultCode != MqttClientSubscribeResultCode.GrantedQoS1))
            {
                return new IOException("The broker refused the subscription to the readings.");
            }

            return await stopped.Task.WaitAsync(stoppingToken);
        }
        finally
        {
            await LeaveAsync(client);
        }
    }

    /// <summary>Returns what the reading changed, or nothing when it was not stored.</summary>
    private async Task<Stored?> HandleAsync(MqttApplicationMessage message, CancellationToken cancellationToken)
    {
        var reading = Parse(message);
        if (reading is null)
        {
            LogSkipped(message, "it is not a reading");
            return null;
        }

        if (message.Topic != Topics.Readings(reading.RoomId))
        {
            LogSkipped(message, $"it names room {reading.RoomId}, which has another topic");
            return null;
        }

        await using var scope = scopes.CreateAsyncScope();
        var handler = scope.ServiceProvider.GetRequiredService<RecordReadingHandler>();
        var result = await handler.HandleAsync(reading, cancellationToken);

        switch (result.Outcome)
        {
            case RecordReadingOutcome.UnknownRoom:
                LogSkipped(message, $"room {reading.RoomId} is not known");
                break;
            case RecordReadingOutcome.OutOfRange:
                LogSkipped(message, "its temperature is not one a sensor can measure");
                break;
            case RecordReadingOutcome.FromTheFuture:
                LogSkipped(message, "it was measured in the future");
                break;
        }

        return result.Outcome == RecordReadingOutcome.Stored ? new Stored(reading.RoomId, result.ChangedAlarmIds) : null;
    }

    private async Task TellAsync(Stored stored, CancellationToken cancellationToken)
    {
        await live.RoomChangedAsync(stored.RoomId, cancellationToken);
        foreach (var alarmId in stored.ChangedAlarmIds)
        {
            await live.AlarmChangedAsync(alarmId, cancellationToken);
        }
    }

    private static ReadingMessage? Parse(MqttApplicationMessage message)
    {
        try
        {
            return JsonSerializer.Deserialize<ReadingMessage>(message.ConvertPayloadToString() ?? "", MessageJson.Options);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private MqttClientOptions ClientOptions()
    {
        var broker = options.Value;

        // The fixed name and the session that never ends make the broker keep the readings while the server is away.
        return new MqttClientOptionsBuilder()
            .WithTcpServer(broker.Host, broker.Port)
            .WithCredentials(broker.Username, broker.Password)
            .WithClientId(broker.ClientId)
            .WithProtocolVersion(MqttProtocolVersion.V500)
            .WithCleanStart(false)
            .WithSessionExpiryInterval(uint.MaxValue)
            .WithTimeout(broker.Timeout)
            .Build();
    }

    private async Task LeaveAsync(IMqttClient client)
    {
        if (!client.IsConnected)
        {
            return;
        }

        try
        {
            await client.DisconnectAsync(
                new MqttClientDisconnectOptionsBuilder().WithSessionExpiryInterval(uint.MaxValue).Build(),
                CancellationToken.None);
        }
        catch (Exception exception)
        {
            logger.LogDebug(exception, "Leaving the broker failed. The connection is dropped.");
        }
    }

    private void LogSkipped(MqttApplicationMessage message, string reason) =>
        logger.LogWarning("Skipped a message on {Topic}: {Reason}.", message.Topic, reason);

    private void LogStopped(Exception problem)
    {
        if (_failing)
        {
            logger.LogDebug(problem, "Still not receiving readings.");
            return;
        }

        _failing = true;
        logger.LogWarning(
            problem,
            "Receiving readings stopped. The broker keeps them. Trying again every {Delay}.",
            options.Value.RetryDelay);
    }

    private void LogWorking()
    {
        if (_failing)
        {
            _failing = false;
            logger.LogInformation("Receiving readings works again.");
        }
    }

    private sealed record Stored(int RoomId, IReadOnlyList<int> ChangedAlarmIds);
}
