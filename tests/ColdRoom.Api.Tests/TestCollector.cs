using System.Globalization;
using ColdRoom.Collector;
using ColdRoom.Collector.Sending;
using ColdRoom.Collector.Storage;
using ColdRoom.Contracts;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ColdRoom.Api.Tests;

/// <summary>
/// The collector's own parts with the settings that ship, the test broker and the clock of the test.
/// The test says when the sensors are read and when the readings are sent, in place of the collector's two loops.
/// </summary>
public sealed class TestCollector : IDisposable
{
    private readonly TempDatabase _file = new();
    private readonly IHost _host;

    public TestCollector(BrokerFixture broker, TimeProvider clock)
    {
        var builder = Host.CreateApplicationBuilder();
        builder.Logging.ClearProviders();
        builder.Configuration.AddJsonFile(Shipped.CollectorFile("appsettings.json"));
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Collector:DatabasePath"] = _file.Path,
            ["Collector:Broker:Port"] = broker.Port.ToString(CultureInfo.InvariantCulture),
            ["Collector:Broker:Password"] = BrokerFixture.CollectorPassword,
        });
        builder.Services.AddSingleton(clock);
        builder.Services.AddCollector(builder.Configuration);
        _host = builder.Build();
    }

    private Outbox Outbox => _host.Services.GetRequiredService<Outbox>();

    /// <summary>Reads every sensor once and saves the readings in the collector's file.</summary>
    public Task CollectAsync(CancellationToken cancellationToken) =>
        _host.Services.GetRequiredService<ReadingCollector>().CollectAsync(cancellationToken);

    /// <summary>One send step, as the send loop makes it.</summary>
    public Task<SendResult> TrySendAsync(CancellationToken cancellationToken) =>
        _host.Services.GetRequiredService<ReadingSender>().SendPendingAsync(cancellationToken);

    /// <summary>Sends step after step until the file is empty, also while the broker has no reader yet.</summary>
    public Task SendAllAsync(CancellationToken cancellationToken) =>
        Poll.UntilAsync(
            async () =>
            {
                await TrySendAsync(cancellationToken);
                return await Outbox.CountAsync(cancellationToken) == 0;
            },
            cancellationToken);

    /// <summary>The readings that wait in the file, oldest first.</summary>
    public Task<IReadOnlyList<ReadingMessage>> WaitingAsync(CancellationToken cancellationToken) =>
        Outbox.OldestAsync(int.MaxValue, cancellationToken);

    /// <summary>Puts readings back into the file, as when the broker's answer got lost and the collector has to send them again.</summary>
    public Task PutBackAsync(IReadOnlyCollection<ReadingMessage> readings, CancellationToken cancellationToken) =>
        Outbox.AddAsync(readings, cancellationToken);

    /// <summary>Changes the warm room in the settings while the collector runs. Nothing means no room is warm.</summary>
    public async Task MakeWarmAsync(int? roomId, CancellationToken cancellationToken)
    {
        var settings = (IConfigurationRoot)_host.Services.GetRequiredService<IConfiguration>();
        settings["Collector:WarmRoomId"] = roomId?.ToString(CultureInfo.InvariantCulture);
        settings.Reload();

        var current = _host.Services.GetRequiredService<IOptionsMonitor<CollectorOptions>>();
        await Poll.UntilAsync(() => Task.FromResult(current.CurrentValue.WarmRoomId == roomId), cancellationToken);
    }

    public void Dispose()
    {
        _host.Dispose();
        _file.Dispose();
    }
}
