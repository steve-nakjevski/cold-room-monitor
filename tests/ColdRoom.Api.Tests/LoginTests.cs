using System.Net;
using System.Net.Http.Json;
using ColdRoom.Infrastructure.Seeding;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace ColdRoom.Api.Tests;

[Collection(ServerCollection.Name)]
public sealed class LoginTests(DatabaseFixture databases, BrokerFixture broker)
{
    private const string Session = "/api/auth/session";
    private const string Login = "/api/auth/login";
    private const string Logout = "/api/auth/logout";
    private const string WrongPassword = "not-the-password";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_session_is_open_and_says_that_nobody_is_logged_in()
    {
        await using var site = new TestSite(databases, broker);
        using var browser = new Browser(site.StartServer());

        using var response = await browser.GetAsync(Session, Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Null((await response.Content.ReadFromJsonAsync<SessionBody>(Ct))!.Email);
    }

    [Fact]
    public async Task The_session_hands_out_the_antiforgery_token_in_a_cookie_the_web_app_can_read()
    {
        await using var site = new TestSite(databases, broker);
        using var browser = new Browser(site.StartServer());

        using var response = await browser.GetAsync(Session, Ct);

        var token = SetCookie(response, Browser.TokenCookie);
        Assert.DoesNotContain("httponly", token);
        Assert.Contains("samesite=strict", token);
        Assert.Contains("path=/", token);
        Assert.False(string.IsNullOrEmpty(browser.Cookie(Browser.TokenCookie)));
    }

    [Fact]
    public async Task A_demo_user_logs_in_and_the_session_knows_who_it_is()
    {
        await using var site = new TestSite(databases, broker);
        using var browser = new Browser(site.StartServer());

        using var login = await browser.TryLogInAsync(Browser.Maria, SeedData.DemoPassword, Ct);

        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        Assert.Equal(Browser.Maria, (await login.Content.ReadFromJsonAsync<SessionBody>(Ct))!.Email);
        using var session = await browser.GetAsync(Session, Ct);
        Assert.Equal(Browser.Maria, (await session.Content.ReadFromJsonAsync<SessionBody>(Ct))!.Email);
    }

    [Fact]
    public async Task The_login_cookie_is_HttpOnly_and_SameSite_Strict_and_ends_with_the_browser_session()
    {
        await using var site = new TestSite(databases, broker);
        using var browser = new Browser(site.StartServer());

        using var login = await browser.TryLogInAsync(Browser.Maria, SeedData.DemoPassword, Ct);

        var cookie = SetCookie(login, Browser.LoginCookie);
        Assert.Contains("httponly", cookie);
        Assert.Contains("samesite=strict", cookie);
        Assert.DoesNotContain("expires=", cookie);
        Assert.DoesNotContain("max-age=", cookie);
    }

    [Theory]
    [InlineData("Development")]
    [InlineData("Demo")]
    public async Task On_plain_http_in_Development_and_Demo_the_cookies_are_not_Secure(string environment)
    {
        await using var site = new TestSite(databases, broker);
        using var browser = new Browser(site.StartServer(environment, ("Database:Seed", "true")));

        using var session = await browser.GetAsync(Session, Ct);
        using var login = await browser.TryLogInAsync(Browser.Maria, SeedData.DemoPassword, Ct);

        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        Assert.All(SetCookies(session), cookie => Assert.DoesNotContain("secure", cookie));
        Assert.All(SetCookies(login), cookie => Assert.DoesNotContain("secure", cookie));
    }

    [Fact]
    public async Task Everywhere_else_every_cookie_is_Secure()
    {
        await using var site = new TestSite(databases, broker);
        var server = site.StartServer("Production");
        await using (var scope = server.Services.CreateAsyncScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
            var created = await users.CreateAsync(
                new IdentityUser { UserName = "nora@example.com", Email = "nora@example.com" }, "Another-pass-1");
            Assert.True(created.Succeeded);
        }

        using var browser = new Browser(server, "https://localhost");

        using var session = await browser.GetAsync(Session, Ct);
        using var login = await browser.TryLogInAsync("nora@example.com", "Another-pass-1", Ct);

        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        Assert.Equal(2, SetCookies(session).Count);
        Assert.All(SetCookies(session), cookie => Assert.Contains("secure", cookie));
        Assert.Contains(SetCookies(login), cookie => cookie.StartsWith(Browser.LoginCookie, StringComparison.OrdinalIgnoreCase));
        Assert.All(SetCookies(login), cookie => Assert.Contains("secure", cookie));
    }

    [Fact]
    public async Task A_wrong_email_a_wrong_password_and_a_locked_account_get_the_same_answer()
    {
        await using var site = new TestSite(databases, broker);
        using var browser = new Browser(site.StartServer());

        using var wrongEmail = await browser.TryLogInAsync("nobody@example.com", SeedData.DemoPassword, Ct);
        var first = await Problem.ReadAsync(wrongEmail, HttpStatusCode.Unauthorized, Ct);
        var answers = new List<string> { Without(first, "traceId") };
        for (var attempt = 1; attempt <= 5; attempt++)
        {
            using var wrongPassword = await browser.TryLogInAsync(Browser.Maria, WrongPassword, Ct);
            answers.Add(Without(await Problem.ReadAsync(wrongPassword, HttpStatusCode.Unauthorized, Ct), "traceId"));
        }

        using var locked = await browser.TryLogInAsync(Browser.Maria, SeedData.DemoPassword, Ct);
        answers.Add(Without(await Problem.ReadAsync(locked, HttpStatusCode.Unauthorized, Ct), "traceId"));

        Assert.Single(answers.Distinct());
        Assert.Null(browser.Cookie(Browser.LoginCookie));
    }

    [Fact]
    public async Task Four_wrong_passwords_do_not_lock_the_account_and_a_login_starts_the_count_again()
    {
        await using var site = new TestSite(databases, broker);
        using var browser = new Browser(site.StartServer());

        for (var round = 1; round <= 2; round++)
        {
            await WrongPasswordsAsync(browser, 4);

            using var login = await browser.TryLogInAsync(Browser.Maria, SeedData.DemoPassword, Ct);
            Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        }
    }

    [Fact]
    public async Task Five_wrong_passwords_lock_the_account_for_5_minutes()
    {
        await using var site = new TestSite(databases, broker);
        using var browser = new Browser(site.StartServer());
        await WrongPasswordsAsync(browser, 5);

        using var atOnce = await browser.TryLogInAsync(Browser.Maria, SeedData.DemoPassword, Ct);
        site.Clock.Advance(TimeSpan.FromMinutes(5));
        using var atTheEnd = await browser.TryLogInAsync(Browser.Maria, SeedData.DemoPassword, Ct);
        site.Clock.Advance(TimeSpan.FromSeconds(1));
        using var after = await browser.TryLogInAsync(Browser.Maria, SeedData.DemoPassword, Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, atOnce.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, atTheEnd.StatusCode);
        Assert.Equal(HttpStatusCode.OK, after.StatusCode);
    }

    [Fact]
    public async Task A_locked_account_does_not_lock_the_other_user()
    {
        await using var site = new TestSite(databases, broker);
        using var browser = new Browser(site.StartServer());
        await WrongPasswordsAsync(browser, 5);

        using var other = await browser.TryLogInAsync(SeedData.UserEmails[1], SeedData.DemoPassword, Ct);

        Assert.Equal(HttpStatusCode.OK, other.StatusCode);
    }

    [Fact]
    public async Task A_login_without_the_antiforgery_token_is_refused()
    {
        await using var site = new TestSite(databases, broker);
        using var browser = new Browser(site.StartServer());
        using var session = await browser.GetAsync(Session, Ct);

        using var login = await browser.PostWithoutTokenAsync(
            Login, new { email = Browser.Maria, password = SeedData.DemoPassword }, Ct);

        await Problem.ReadAsync(login, HttpStatusCode.BadRequest, Ct);
        Assert.Null(browser.Cookie(Browser.LoginCookie));
    }

    [Fact]
    public async Task A_login_without_email_and_password_gets_the_answer_for_a_wrong_password()
    {
        await using var site = new TestSite(databases, broker);
        using var browser = new Browser(site.StartServer());
        using var session = await browser.GetAsync(Session, Ct);

        using var login = await browser.PostAsync(Login, new { }, Ct);

        await Problem.ReadAsync(login, HttpStatusCode.Unauthorized, Ct);
    }

    [Fact]
    public async Task Logging_out_ends_the_session()
    {
        await using var site = new TestSite(databases, broker);
        using var browser = new Browser(site.StartServer());
        await browser.LogInAsync(Ct);

        using var logout = await browser.PostAsync(Logout, null, Ct);

        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        Assert.Null(browser.Cookie(Browser.LoginCookie));
        using var session = await browser.GetAsync(Session, Ct);
        Assert.Null((await session.Content.ReadFromJsonAsync<SessionBody>(Ct))!.Email);
    }

    [Fact]
    public async Task After_logging_out_the_next_login_works_without_asking_for_a_new_token()
    {
        await using var site = new TestSite(databases, broker);
        using var browser = new Browser(site.StartServer());
        await browser.LogInAsync(Ct);
        using var logout = await browser.PostAsync(Logout, null, Ct);

        using var login = await browser.PostAsync(
            Login, new { email = Browser.Maria, password = SeedData.DemoPassword }, Ct);

        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
    }

    [Fact]
    public async Task Logging_out_needs_a_login_and_the_answer_is_401_not_a_redirect()
    {
        await using var site = new TestSite(databases, broker);
        using var browser = new Browser(site.StartServer());
        using var session = await browser.GetAsync(Session, Ct);

        using var logout = await browser.PostAsync(Logout, null, Ct);

        await Problem.ReadAsync(logout, HttpStatusCode.Unauthorized, Ct);
        Assert.Null(logout.Headers.Location);
    }

    [Fact]
    public async Task Logging_out_without_the_antiforgery_token_is_refused_and_the_session_goes_on()
    {
        await using var site = new TestSite(databases, broker);
        using var browser = new Browser(site.StartServer());
        await browser.LogInAsync(Ct);

        using var logout = await browser.PostWithoutTokenAsync(Logout, null, Ct);

        await Problem.ReadAsync(logout, HttpStatusCode.BadRequest, Ct);
        using var session = await browser.GetAsync(Session, Ct);
        Assert.Equal(Browser.Maria, (await session.Content.ReadFromJsonAsync<SessionBody>(Ct))!.Email);
    }

    [Fact]
    public async Task A_login_goes_on_after_a_restart_when_the_keys_are_kept()
    {
        var keys = Directory.CreateTempSubdirectory("coldroom-keys-");
        try
        {
            await using var site = new TestSite(databases, broker);
            using var before = new Browser(site.StartServer("Development", ("Login:KeysPath", keys.FullName)));
            await before.LogInAsync(Ct);

            using var after = new Browser(site.StartServer("Development", ("Login:KeysPath", keys.FullName)), before);
            using var session = await after.GetAsync(Session, Ct);

            Assert.Equal(Browser.Maria, (await session.Content.ReadFromJsonAsync<SessionBody>(Ct))!.Email);
            Assert.NotEmpty(keys.GetFiles("key-*.xml"));
        }
        finally
        {
            keys.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task The_token_of_another_browser_is_refused()
    {
        await using var site = new TestSite(databases, broker);
        var server = site.StartServer();
        using var browser = new Browser(server);
        using var other = new Browser(server);
        using var session = await browser.GetAsync(Session, Ct);
        using var otherSession = await other.GetAsync(Session, Ct);

        using var request = new HttpRequestMessage(HttpMethod.Post, Login)
        {
            Content = JsonContent.Create(new { email = Browser.Maria, password = SeedData.DemoPassword }),
        };
        request.Headers.Add(Browser.TokenHeader, other.Cookie(Browser.TokenCookie));
        using var login = await browser.SendAsync(request, Ct);

        await Problem.ReadAsync(login, HttpStatusCode.BadRequest, Ct);
    }

    private static async Task WrongPasswordsAsync(Browser browser, int count)
    {
        for (var attempt = 1; attempt <= count; attempt++)
        {
            using var response = await browser.TryLogInAsync(Browser.Maria, WrongPassword, Ct);
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }
    }

    private static IReadOnlyList<string> SetCookies(HttpResponseMessage response) =>
        response.Headers.TryGetValues("Set-Cookie", out var values) ? [.. values.Select(value => value.ToLowerInvariant())] : [];

    private static string SetCookie(HttpResponseMessage response, string name) =>
        Assert.Single(SetCookies(response), cookie => cookie.StartsWith(name.ToLowerInvariant() + "=", StringComparison.Ordinal));

    private static string Without(System.Text.Json.JsonElement problem, string field) =>
        string.Join(
            "\n",
            problem.EnumerateObject().Where(property => property.Name != field).Select(property => $"{property.Name}={property.Value}"));

    private sealed record SessionBody(string? Email);
}
