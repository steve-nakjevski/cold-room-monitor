using ColdRoom.Application.Readings;
using ColdRoom.Application.Silence;
using Microsoft.Extensions.DependencyInjection;

namespace ColdRoom.Application;

public static class ApplicationServices
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddSingleton<WriteLock>();
        services.AddScoped<RecordReadingHandler>();
        services.AddScoped<CheckSilenceHandler>();

        return services;
    }
}
