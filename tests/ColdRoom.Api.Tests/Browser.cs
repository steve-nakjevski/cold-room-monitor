using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ColdRoom.Infrastructure.Seeding;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Mvc.Testing.Handlers;
using Microsoft.AspNetCore.SignalR.Client;

namespace ColdRoom.Api.Tests;

/// <summary>
/// Talks to the server like the web app in a browser: it keeps the cookies, and with every
/// POST it sends the antiforgery token from its cookie back in the header.
/// </summary>
public sealed class Browser : IDisposable
{
    public const string TokenCookie = "XSRF-TOKEN";
    public const string TokenHeader = "X-XSRF-TOKEN";
    public const string LoginCookie = ".AspNetCore.Identity.Application";

    private readonly CookieContainer _cookies;
    private readonly WebApplicationFactory<Program> _server;
    private readonly Uri _origin;
    private readonly HttpClient _http;

    public Browser(WebApplicationFactory<Program> server, string origin = "http://localhost")
        : this(server, origin, new CookieContainer())
    {
    }

    /// <summary>The same browser after the server was started again: it still has its cookies.</summary>
    public Browser(WebApplicationFactory<Program> server, Browser before)
        : this(server, before._origin.ToString(), before._cookies)
    {
    }

    private Browser(WebApplicationFactory<Program> server, string origin, CookieContainer cookies)
    {
        _cookies = cookies;
        _server = server;
        _origin = new Uri(origin);
        _http = server.CreateDefaultClient(_origin, new CookieContainerHandler(_cookies));
    }

    public static string Maria => SeedData.UserEmails[0];

    public string? Cookie(string name) => _cookies.GetCookies(_origin)[name]?.Value;

    public Task<HttpResponseMessage> GetAsync(string path, CancellationToken cancellationToken) =>
        _http.GetAsync(path, cancellationToken);

    public async Task<JsonElement> GetJsonAsync(string path, CancellationToken cancellationToken)
    {
        using var response = await GetAsync(path, cancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        return await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
    }

    public Task<HttpResponseMessage> PostAsync(string path, object? body, CancellationToken cancellationToken) =>
        SendAsync(path, body, Cookie(TokenCookie), cancellationToken);

    public Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
        _http.SendAsync(request, cancellationToken);

    public Task<HttpResponseMessage> PostWithoutTokenAsync(
        string path, object? body, CancellationToken cancellationToken) =>
        SendAsync(path, body, token: null, cancellationToken);

    public async Task<HttpResponseMessage> TryLogInAsync(
        string email, string password, CancellationToken cancellationToken)
    {
        if (Cookie(TokenCookie) is null)
        {
            using var session = await GetAsync("/api/auth/session", cancellationToken);
        }

        return await PostAsync("/api/auth/login", new { email, password }, cancellationToken);
    }

    public async Task LogInAsync(CancellationToken cancellationToken)
    {
        using var response = await TryLogInAsync(Maria, SeedData.DemoPassword, cancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    /// <summary>Opens the live connection with the cookies this browser has now.</summary>
    public async Task<LivePage> OpenLiveAsync(CancellationToken cancellationToken)
    {
        var connection = new HubConnectionBuilder()
            .WithUrl(
                new Uri(_origin, "/hubs/live"),
                options =>
                {
                    options.HttpMessageHandlerFactory = _ => _server.Server.CreateHandler();
                    options.Transports = HttpTransportType.LongPolling;
                    if (_cookies.GetCookieHeader(_origin) is { Length: > 0 } cookies)
                    {
                        options.Headers["Cookie"] = cookies;
                    }
                })
            .Build();
        var page = new LivePage(connection);
        try
        {
            await connection.StartAsync(cancellationToken);
        }
        catch
        {
            await page.DisposeAsync();
            throw;
        }

        return page;
    }

    public void Dispose() => _http.Dispose();

    private Task<HttpResponseMessage> SendAsync(
        string path, object? body, string? token, CancellationToken cancellationToken)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, path);
        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        if (token is not null)
        {
            request.Headers.Add(TokenHeader, token);
        }

        return _http.SendAsync(request, cancellationToken);
    }
}
