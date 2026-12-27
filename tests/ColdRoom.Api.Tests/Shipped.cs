using ColdRoom.Collector;
using Microsoft.Extensions.Configuration;

namespace ColdRoom.Api.Tests;

/// <summary>The settings files as they are in the repo, copied next to the tests.</summary>
public static class Shipped
{
    public static string CollectorFile(string name) => Path.Combine(AppContext.BaseDirectory, "collector", name);

    public static IConfigurationRoot Api(string name) => new ConfigurationBuilder()
        .AddJsonFile(Path.Combine(AppContext.BaseDirectory, "api", name))
        .Build();

    public static CollectorOptions Collector() => new ConfigurationBuilder()
        .AddJsonFile(CollectorFile("appsettings.json"))
        .Build()
        .GetSection(CollectorOptions.SectionName)
        .Get<CollectorOptions>()!;
}
