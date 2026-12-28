using System.Net;

namespace ColdRoom.Api.Tests;

[Collection(ServerCollection.Name)]
public sealed class WebAppTests(DatabaseFixture databases, BrokerFixture broker) : IAsyncDisposable
{
    private readonly BuiltApp _app = new();
    private readonly TestSite _site = new(databases, broker);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask DisposeAsync()
    {
        await _site.DisposeAsync();
        _app.Dispose();
    }

    [Fact]
    public async Task Every_page_of_the_app_opens_without_a_login_and_is_checked_each_time()
    {
        using var browser = Start();

        foreach (var path in new[] { "/", "/index.html", "/login", "/rooms/4", "/alarms?state=open" })
        {
            using var response = await browser.GetAsync(path, Ct);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal("text/html", response.Content.Headers.ContentType?.MediaType);
            Assert.Equal(BuiltApp.StartPage, await response.Content.ReadAsStringAsync(Ct));
            Assert.Equal("no-cache", response.Headers.CacheControl?.ToString());
        }
    }

    [Fact]
    public async Task A_file_with_a_hash_in_its_name_is_kept_for_a_year()
    {
        using var browser = Start();

        using var response = await browser.GetAsync(BuiltApp.Script, Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("public, max-age=31536000, immutable", Assert.Single(response.Headers.GetValues("Cache-Control")));
    }

    [Fact]
    public async Task A_file_without_a_hash_is_checked_each_time()
    {
        using var browser = Start();

        using var response = await browser.GetAsync(BuiltApp.Icon, Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("no-cache", response.Headers.CacheControl?.ToString());
    }

    [Theory]
    [InlineData("/api")]
    [InlineData("/api/nothing")]
    [InlineData("/api/rooms/four")]
    [InlineData("/api/nothing.js")]
    [InlineData("/hubs")]
    [InlineData("/hubs/nothing")]
    public async Task An_unknown_path_of_the_server_never_answers_with_the_start_page(string path)
    {
        using var browser = Start();

        using var before = await browser.GetAsync(path, Ct);
        await browser.LogInAsync(Ct);
        using var after = await browser.GetAsync(path, Ct);

        await Problem.ReadAsync(before, HttpStatusCode.Unauthorized, Ct);
        await Problem.ReadAsync(after, HttpStatusCode.NotFound, Ct);
    }

    private Browser Start() => new(_site.StartServer("Development", _app.Setting));
}
