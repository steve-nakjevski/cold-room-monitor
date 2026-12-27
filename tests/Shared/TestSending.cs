using ColdRoom.Collector;
using ColdRoom.Collector.Sending;

namespace ColdRoom.TestSupport;

public static class TestSending
{
    /// <summary>Settings that point at the test broker, with the collector's login, and at the test's database file.</summary>
    public static CollectorOptions Options(BrokerFixture broker, TempDatabase database)
    {
        var options = new CollectorOptions { DatabasePath = database.Path };
        options.Broker.Port = broker.Port;
        options.Broker.Password = BrokerFixture.CollectorPassword;
        return options;
    }

    /// <summary>Sends batch after batch until the file is empty. Fails the test when the broker refuses.</summary>
    public static async Task SendAllAsync(this ReadingSender sender, CancellationToken cancellationToken)
    {
        SendResult result;
        do
        {
            result = await sender.SendPendingAsync(cancellationToken);
            Assert.False(result.Failed);
        }
        while (result.Sent > 0);
    }
}
