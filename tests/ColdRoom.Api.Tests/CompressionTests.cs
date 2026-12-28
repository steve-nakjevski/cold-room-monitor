using System.IO.Compression;
using System.Net;
using ColdRoom.Domain;

namespace ColdRoom.Api.Tests;

[Collection(ServerCollection.Name)]
public sealed class CompressionTests(DatabaseFixture databases, BrokerFixture broker) : IAsyncDisposable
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
    [InlineData("http://localhost")]
    [InlineData("https://localhost")]
    public async Task The_readings_of_a_room_are_compressed(string origin)
    {
        using var browser = Start(origin);
        await _site.AddReadingsAsync(
            Ct,
            [.. Enumerable.Range(1, 200).Select(step =>
                new Reading(4, TestSite.Start.AddSeconds(-10 * step), 4.0m + step % 7))]);
        await browser.LogInAsync(Ct);

        using var plain = await browser.GetAsync("/api/rooms/4/readings", Ct);
        using var compressed = await AskCompressedAsync(browser, HttpMethod.Get, "/api/rooms/4/readings");

        var expected = await plain.Content.ReadAsStringAsync(Ct);
        Assert.Empty(plain.Content.Headers.ContentEncoding);
        Assert.Equal("gzip", Assert.Single(compressed.Content.Headers.ContentEncoding));
        var bytes = await compressed.Content.ReadAsByteArrayAsync(Ct);
        await using var unzip = new GZipStream(new MemoryStream(bytes), CompressionMode.Decompress);
        using var reader = new StreamReader(unzip);
        Assert.Equal(expected, await reader.ReadToEndAsync(Ct));
        Assert.True(bytes.Length < expected.Length / 4, $"{bytes.Length} of {expected.Length} bytes");
    }

    [Theory]
    [InlineData("/")]
    [InlineData(BuiltApp.Script)]
    public async Task The_files_of_the_app_are_compressed(string path)
    {
        using var browser = Start();

        using var response = await AskCompressedAsync(browser, HttpMethod.Get, path);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("gzip", Assert.Single(response.Content.Headers.ContentEncoding));
    }

    /// <summary>These can hold a secret or text somebody typed, and then the size of the answer would tell about it.</summary>
    [Fact]
    public async Task No_other_answer_is_compressed()
    {
        using var browser = Start();
        using var session = await AskCompressedAsync(browser, HttpMethod.Get, "/api/auth/session");
        using var login = await AskCompressedAsync(browser, HttpMethod.Post, "/api/auth/login");
        await browser.LogInAsync(Ct);
        using var rooms = await AskCompressedAsync(browser, HttpMethod.Get, "/api/rooms");
        using var room = await AskCompressedAsync(browser, HttpMethod.Get, "/api/rooms/4");
        using var alarms = await AskCompressedAsync(browser, HttpMethod.Get, "/api/alarms");
        using var live = await AskCompressedAsync(browser, HttpMethod.Post, "/hubs/live/negotiate");

        Assert.Equal(HttpStatusCode.OK, rooms.StatusCode);
        Assert.Equal(HttpStatusCode.OK, alarms.StatusCode);
        Assert.All([session, login, rooms, room, alarms, live], response =>
            Assert.Empty(response.Content.Headers.ContentEncoding));
    }

    private static Task<HttpResponseMessage> AskCompressedAsync(Browser browser, HttpMethod method, string path)
    {
        var request = new HttpRequestMessage(method, path);
        request.Headers.Add("Accept-Encoding", "gzip");
        return browser.SendAsync(request, Ct);
    }

    private Browser Start(string origin = "http://localhost") =>
        new(_site.StartServer("Development", _app.Setting), origin);
}
