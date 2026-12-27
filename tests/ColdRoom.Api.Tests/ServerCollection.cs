namespace ColdRoom.Api.Tests;

[CollectionDefinition(Name)]
public sealed class ServerCollection : ICollectionFixture<BrokerFixture>, ICollectionFixture<DatabaseFixture>
{
    public const string Name = "Server";
}
