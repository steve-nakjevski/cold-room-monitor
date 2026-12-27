using ColdRoom.Application.Readings;
using Microsoft.Extensions.DependencyInjection;

namespace ColdRoom.Application;

public static class ApplicationServices
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<RecordReadingHandler>();

        return services;
    }
}
