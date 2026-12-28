using System.Net;
using Microsoft.EntityFrameworkCore;

namespace ColdRoom.Api.Tests;

[Collection(ServerCollection.Name)]
public sealed class SecurityHeadersTests(DatabaseFixture databases, BrokerFixture broker) : IAsyncDisposable
{
    private readonly BuiltApp _app = new();
    private readonly TestSite _site = new(databases, broker);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask DisposeAsync()
    {
        await _site.DisposeAsync();
        _app.Dispose();
    }

    [Theory]
    [InlineData("/", HttpStatusCode.OK)]
    [InlineData(BuiltApp.Script, HttpStatusCode.OK)]
    [InlineData("/api/auth/session", HttpStatusCode.OK)]
    [InlineData("/api/rooms", HttpStatusCode.Unauthorized)]
    [InlineData("/hubs/live", HttpStatusCode.Unauthorized)]
    public async Task Every_answer_carries_the_headers(string path, HttpStatusCode status)
    {
        using var browser = Start();

        using var response = await browser.GetAsync(path, Ct);

        Assert.Equal(status, response.StatusCode);
        AssertHeaders(response);
    }

    [Fact]
    public async Task A_failure_in_the_server_carries_them_too()
    {
        using var browser = Start();
        await browser.LogInAsync(Ct);
        await using (var database = _site.Database())
        {
            await database.Database.ExecuteSqlAsync($"ALTER TABLE \"Rooms\" RENAME TO \"Gone\"", Ct);
        }

        using var response = await browser.GetAsync("/api/rooms", Ct);

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        AssertHeaders(response);
        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
    }

    [Fact]
    public async Task No_answer_of_the_api_is_kept_by_the_browser()
    {
        using var browser = Start();
        using var refused = await browser.GetAsync("/api/rooms", Ct);
        using var session = await browser.GetAsync("/api/auth/session", Ct);
        await browser.LogInAsync(Ct);
        using var rooms = await browser.GetAsync("/api/rooms", Ct);

        Assert.Equal(HttpStatusCode.OK, rooms.StatusCode);
        Assert.All([refused, session, rooms], response =>
            Assert.Equal("no-store", response.Headers.CacheControl?.ToString()));
    }

    private static void AssertHeaders(HttpResponseMessage response)
    {
        Assert.Equal(
            "default-src 'self'; style-src 'self' 'unsafe-inline'; object-src 'none'; base-uri 'self'; "
            + "form-action 'self'; frame-ancestors 'none'",
            Header(response, "Content-Security-Policy"));
        Assert.Equal("nosniff", Header(response, "X-Content-Type-Options"));
        Assert.Equal("no-referrer", Header(response, "Referrer-Policy"));
        Assert.Equal("camera=(), geolocation=(), microphone=()", Header(response, "Permissions-Policy"));
    }

    private static string Header(HttpResponseMessage response, string name) =>
        Assert.Single(response.Headers.GetValues(name));

    private Browser Start() => new(_site.StartServer("Development", _app.Setting));
}
