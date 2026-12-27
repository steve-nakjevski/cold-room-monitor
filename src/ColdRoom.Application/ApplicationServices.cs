using ColdRoom.Application.Alarms;
using ColdRoom.Application.Readings;
using ColdRoom.Application.Rooms;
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
        services.AddScoped<ListRoomsHandler>();
        services.AddScoped<GetRoomHandler>();
        services.AddScoped<ListReadingsHandler>();
        services.AddScoped<ListAlarmsHandler>();
        services.AddScoped<ConfirmAlarmHandler>();

        return services;
    }
}
