using ColdRoom.Contracts;
using MQTTnet;
using MQTTnet.Protocol;

namespace ColdRoom.Collector.Tests;

[Collection(BrokerCollection.Name)]
public sealed class BrokerAccessTests(BrokerFixture broker)
{
    [Fact]
    public async Task A_client_without_a_password_is_refused()
    {
        using var client = new MqttClientFactory().CreateMqttClient();

        var result = await client.ConnectAsync(broker.Options(username: null, password: null).Build(), Ct);

        Assert.Equal(MqttClientConnectResultCode.NotAuthorized, result.ResultCode);
        Assert.False(client.IsConnected);
    }

    [Fact]
    public async Task A_client_with_a_wrong_password_is_refused()
    {
        using var client = new MqttClientFactory().CreateMqttClient();

        var result = await client.ConnectAsync(broker.Options("collector", "wrong").Build(), Ct);

        Assert.Equal(MqttClientConnectResultCode.NotAuthorized, result.ResultCode);
        Assert.False(client.IsConnected);
    }

    [Fact]
    public async Task The_collector_may_send_a_reading()
    {
        using var client = await ConnectAsync("collector", BrokerFixture.CollectorPassword);

        var result = await client.PublishAsync(Message(Topics.Readings(4)), Ct);

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task The_collector_may_not_send_to_another_topic()
    {
        using var client = await ConnectAsync("collector", BrokerFixture.CollectorPassword);

        var result = await client.PublishAsync(Message("coldroom/rooms/4/limits"), Ct);

        Assert.Equal(MqttClientPublishReasonCode.NotAuthorized, result.ReasonCode);
    }

    [Fact]
    public async Task The_collector_gets_no_readings()
    {
        // Mosquitto accepts the subscription and then delivers nothing, so the test looks at what arrives.
        using var server = await ConnectAsync("server", BrokerFixture.ServerPassword);
        using var reader = await ConnectAsync("collector", BrokerFixture.CollectorPassword);
        using var sender = await ConnectAsync("collector", BrokerFixture.CollectorPassword);
        var atServer = 0;
        var atReader = 0;
        server.ApplicationMessageReceivedAsync += _ =>
        {
            Interlocked.Increment(ref atServer);
            return Task.CompletedTask;
        };
        reader.ApplicationMessageReceivedAsync += _ =>
        {
            Interlocked.Increment(ref atReader);
            return Task.CompletedTask;
        };
        await server.SubscribeAsync(Subscription(), Ct);
        await reader.SubscribeAsync(Subscription(), Ct);

        await sender.PublishAsync(Message(Topics.Readings(4)), Ct);

        await Poll.UntilAsync(() => Task.FromResult(Volatile.Read(ref atServer) == 1), Ct);
        await reader.PingAsync(Ct);
        Assert.Equal(0, Volatile.Read(ref atReader));
    }

    [Fact]
    public async Task The_server_may_read_readings()
    {
        using var client = await ConnectAsync("server", BrokerFixture.ServerPassword);

        var result = await client.SubscribeAsync(Subscription(), Ct);

        Assert.Equal(MqttClientSubscribeResultCode.GrantedQoS1, Assert.Single(result.Items).ResultCode);
    }

    [Fact]
    public async Task The_server_may_not_send_a_reading()
    {
        using var client = await ConnectAsync("server", BrokerFixture.ServerPassword);

        var result = await client.PublishAsync(Message(Topics.Readings(4)), Ct);

        Assert.Equal(MqttClientPublishReasonCode.NotAuthorized, result.ReasonCode);
    }

    [Fact]
    public void The_tests_run_the_broker_image_that_compose_starts()
    {
        var compose = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "compose.yaml"));

        Assert.Contains($"image: {BrokerFixture.Image}", compose);
    }

    [Fact]
    public void Compose_opens_the_broker_port_on_this_machine_only()
    {
        var compose = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "compose.yaml"));

        Assert.Contains("\"127.0.0.1:${BROKER_PORT:-1883}:1883\"", compose);
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static MqttApplicationMessage Message(string topic) => new MqttApplicationMessageBuilder()
        .WithTopic(topic)
        .WithPayload("{}")
        .WithQualityOfServiceLevel(MqttQualityOfServiceLevel.AtLeastOnce)
        .Build();

    private static MqttClientSubscribeOptions Subscription() => new MqttClientSubscribeOptionsBuilder()
        .WithTopicFilter(Topics.AllReadings, MqttQualityOfServiceLevel.AtLeastOnce)
        .Build();

    private async Task<IMqttClient> ConnectAsync(string username, string password)
    {
        var client = new MqttClientFactory().CreateMqttClient();
        await client.ConnectAsync(broker.Options(username, password).Build(), Ct);
        return client;
    }
}
