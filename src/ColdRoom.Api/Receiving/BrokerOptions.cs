namespace ColdRoom.Api.Receiving;

public sealed class BrokerOptions
{
    public const string SectionName = "Broker";

    public string Host { get; set; } = "127.0.0.1";

    public int Port { get; set; } = 1883;

    public string Username { get; set; } = "server";

    public string Password { get; set; } = "";

    /// <summary>The broker keeps the waiting readings under this name, so it must stay the same.</summary>
    public string ClientId { get; set; } = "coldroom-server";

    public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(10);

    public TimeSpan RetryDelay { get; set; } = TimeSpan.FromSeconds(5);
}
