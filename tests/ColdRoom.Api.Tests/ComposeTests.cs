namespace ColdRoom.Api.Tests;

public sealed class ComposeTests
{
    private static readonly string Compose = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "compose.yaml"));

    [Fact]
    public void The_tests_run_the_database_image_that_compose_starts()
    {
        Assert.Contains($"image: {DatabaseFixture.Image}", Compose);
    }

    [Fact]
    public void Compose_opens_the_database_port_on_this_machine_only()
    {
        Assert.Contains("\"127.0.0.1:${DATABASE_PORT:-5433}:5432\"", Compose);
        Assert.Single(Compose.Split('\n'), line => line.Contains(":5432"));
    }
}
