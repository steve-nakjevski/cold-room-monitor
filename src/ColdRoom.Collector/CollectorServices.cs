using ColdRoom.Collector.Sending;
using ColdRoom.Collector.Sensors;
using ColdRoom.Collector.Storage;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace ColdRoom.Collector;

public static class CollectorServices
{
    public static IServiceCollection AddCollector(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<CollectorOptions>(configuration.GetSection(CollectorOptions.SectionName));
        services.TryAddSingleton(TimeProvider.System);

        services.AddSingleton<ISensorReader, SimulatedSensorReader>();
        services.AddSingleton<Outbox>();
        services.AddSingleton<ReadingCollector>();
        services.AddSingleton<ReadingSender>();

        services.AddHostedService<CollectLoop>();
        services.AddHostedService<SendLoop>();

        return services;
    }
}
