using System.Net;
using System.Text.RegularExpressions;
using ColdRoom.Api.Web;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace ColdRoom.Api.Tests;

[Collection(ServerCollection.Name)]
public sealed partial class OpenEndpointsTests(DatabaseFixture databases, BrokerFixture broker) : IAsyncDisposable
{
    private readonly TestSite _site = new(databases, broker);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public ValueTask DisposeAsync() => _site.DisposeAsync();

    /// <summary>Asks every endpoint the server has, so a new one that is left open fails here.</summary>
    [Fact]
    public async Task Without_a_login_everything_answers_401_but_the_session_the_login_and_the_start_page()
    {
        var server = _site.StartServer();
        using var browser = new Browser(server);
        var asked = new List<string>();
        var open = new List<string>();

        foreach (var endpoint in server.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>())
        {
            var path = Parameter().Replace(endpoint.RoutePattern.RawText!, "1");
            // The live connection names no method, so it is asked with both.
            foreach (var method in endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods ?? ["GET", "POST"])
            {
                using var response = await browser.SendAsync(new HttpRequestMessage(new HttpMethod(method), path), Ct);
                asked.Add($"{method} {endpoint.RoutePattern.RawText}");
                if (response.StatusCode != HttpStatusCode.Unauthorized)
                {
                    open.Add(asked[^1]);
                }
            }
        }

        Assert.Equal(
            ["GET /api/auth/session", $"GET {WebApp.Pages}", $"HEAD {WebApp.Pages}", "POST /api/auth/login"],
            open.Order(StringComparer.Ordinal));
        Assert.Contains("POST /api/alarms/{id:int}/confirm", asked);
        Assert.Contains("POST /hubs/live/negotiate", asked);
    }

    [GeneratedRegex(@"\{[^}]+\}")]
    private static partial Regex Parameter();
}
