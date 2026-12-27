using System.Net;
using System.Net.Sockets;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using MQTTnet;
using MQTTnet.Formatter;

namespace ColdRoom.Collector.Tests;

/// <summary>
/// Mosquitto in Docker, started with the files from the broker folder, the same ones compose.yaml uses.
/// The port on this machine is fixed, so the address stays the same when a test stops and starts the broker.
/// </summary>
public sealed class BrokerFixture : IAsyncLifetime
{
    public const string Image = "eclipse-mosquitto:2.1.4-alpine";
    public const string CollectorPassword = "collector-test";
    public const string ServerPassword = "server-test";

    private readonly IContainer _container;

    public BrokerFixture()
    {
        Port = FreePort();
        _container = new ContainerBuilder(Image)
            .WithResourceMapping(
                DirectoryPath.Of(Path.Combine(AppContext.BaseDirectory, "broker")),
                DirectoryPath.Of("/mosquitto/config/"))
            .WithEnvironment("COLLECTOR_PASSWORD", CollectorPassword)
            .WithEnvironment("SERVER_PASSWORD", ServerPassword)
            .WithCommand("/bin/sh", "/mosquitto/config/start.sh")
            .WithPortBinding(Port, 1883)
            .WithWaitStrategy(Wait.ForUnixContainer().UntilInternalTcpPortIsAvailable(1883))
            .Build();
    }

    public int Port { get; }

    public async ValueTask InitializeAsync() => await _container.StartAsync();

    public async ValueTask DisposeAsync() => await _container.DisposeAsync();

    public Task StopAsync(CancellationToken cancellationToken) => _container.StopAsync(cancellationToken);

    public Task StartAsync(CancellationToken cancellationToken) => _container.StartAsync(cancellationToken);

    public MqttClientOptionsBuilder Options(string? username, string? password)
    {
        var builder = new MqttClientOptionsBuilder()
            .WithTcpServer("127.0.0.1", Port)
            .WithProtocolVersion(MqttProtocolVersion.V500)
            .WithTimeout(TimeSpan.FromSeconds(10));

        return username is null ? builder : builder.WithCredentials(username, password);
    }

    private static int FreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }
}

[CollectionDefinition(Name)]
public sealed class BrokerCollection : ICollectionFixture<BrokerFixture>
{
    public const string Name = "Broker";
}
