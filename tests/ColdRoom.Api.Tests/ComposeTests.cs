using System.Text.RegularExpressions;

namespace ColdRoom.Api.Tests;

public sealed partial class ComposeTests
{
    private static readonly string Compose = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "compose.yaml"));

    [Fact]
    public void The_tests_run_the_database_image_that_compose_starts()
    {
        Assert.Contains($"image: {DatabaseFixture.Image}", Compose);
    }

    [Fact]
    public void Compose_opens_every_port_on_this_machine_only()
    {
        // A port on this machine, a colon and a port in the container, with or without an address in front.
        var ports = Ports().Matches(Compose).Select(match => match.Groups[1].Value);

        Assert.Equal(
            [
                "127.0.0.1:${BROKER_PORT:-1883}:1883",
                "127.0.0.1:${DATABASE_PORT:-5433}:5432",
                "127.0.0.1:${SERVER_PORT:-5080}:8080",
            ],
            ports.Order());
    }

    [Fact]
    public void The_server_logs_in_at_the_broker_and_the_database_with_the_passwords_compose_gives_them()
    {
        Assert.Equal(Value("SERVER_PASSWORD"), Value("Broker__Password"));
        Assert.Contains($"Password={Value("POSTGRES_PASSWORD")}", Value("ConnectionStrings__Database"));
    }

    [Fact]
    public void The_collector_logs_in_at_the_broker_with_the_password_compose_gives_it()
    {
        Assert.Equal(Value("COLLECTOR_PASSWORD"), Value("Collector__Broker__Password"));
    }

    private static string Value(string name) =>
        Assert.Single(Compose.ReplaceLineEndings("\n").Split('\n'), line => line.Contains($" {name}: "))
            .Split(": ", 2)[1];

    [GeneratedRegex(@"^\s+- ""?([^""\s]*:\d+)""?\s*$", RegexOptions.Multiline)]
    private static partial Regex Ports();
}
