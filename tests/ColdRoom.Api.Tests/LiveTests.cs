using System.Net;
using ColdRoom.Api.Live;
using ColdRoom.Contracts;
using ColdRoom.Domain;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using MQTTnet;

namespace ColdRoom.Api.Tests;

/// <summary>What the server tells the open pages. A message carries only the number of what changed.</summary>
[Collection(ServerCollection.Name)]
public sealed class LiveTests(DatabaseFixture databases, BrokerFixture broker) : IAsyncDisposable
{
    private const int Dairy = 1;
    private const int Fish = 4;

    private readonly TestSite _site = new(databases, broker);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public ValueTask DisposeAsync() => _site.DisposeAsync();

    [Fact]
    public async Task Without_a_login_the_live_connection_is_refused()
    {
        using var browser = new Browser(_site.StartServer());

        var refused = await Assert.ThrowsAsync<HttpRequestException>(() => browser.OpenLiveAsync(Ct));

        Assert.Equal(HttpStatusCode.Unauthorized, refused.StatusCode);
    }

    [Theory]
    [InlineData("POST", "/hubs/live/negotiate?negotiateVersion=1")]
    [InlineData("GET", "/hubs/live")]
    [InlineData("POST", "/hubs/live")]
    public async Task Without_a_login_every_path_of_the_live_connection_answers_401(string method, string path)
    {
        using var browser = new Browser(_site.StartServer());

        using var response = await browser.SendAsync(new HttpRequestMessage(new HttpMethod(method), path), Ct);

        await Problem.ReadAsync(response, HttpStatusCode.Unauthorized, Ct);
    }

    [Fact]
    public async Task A_stored_reading_tells_the_pages_which_room_changed_and_the_new_state_can_be_read()
    {
        using var browser = await LoggedInAsync();
        await using var page = await browser.OpenLiveAsync(Ct);

        await _site.Publisher.SendAsync(new ReadingMessage(Dairy, TestSite.Start, 4.5m), Ct);
        await page.RoomsAsync(1, Ct);

        Assert.Equal([Dairy], page.Rooms);
        var room = await browser.GetJsonAsync("/api/rooms/1", Ct);
        Assert.Equal(4.5m, room.GetProperty("currentTemperature").GetDecimal());
    }

    [Fact]
    public async Task Every_open_page_is_told()
    {
        var server = _site.StartServer();
        using var maria = new Browser(server);
        using var jonas = new Browser(server);
        await maria.LogInAsync(Ct);
        using var login = await jonas.TryLogInAsync("jonas@example.com", "ColdRoom-demo-1", Ct);
        await using var first = await maria.OpenLiveAsync(Ct);
        await using var second = await jonas.OpenLiveAsync(Ct);

        await _site.Publisher.SendAsync(new ReadingMessage(Fish, TestSite.Start, 1.5m), Ct);
        await first.RoomsAsync(1, Ct);
        await second.RoomsAsync(1, Ct);

        Assert.Equal([Fish], first.Rooms);
        Assert.Equal([Fish], second.Rooms);
    }

    [Fact]
    public async Task A_reading_that_is_not_stored_tells_nothing()
    {
        using var browser = await LoggedInAsync();
        await using var page = await browser.OpenLiveAsync(Ct);
        var reading = new ReadingMessage(Dairy, TestSite.Start, 4.5m);

        await _site.Publisher.SendAsync(reading, Ct);
        await PublishAsync(reading);
        await PublishAsync(new ReadingMessage(99, TestSite.Start, 4.5m));
        await PublishAsync(new ReadingMessage(Dairy, TestSite.Start.AddMinutes(2), 4.5m));
        await PublishAsync(new ReadingMessage(Fish, TestSite.Start, 1.5m));
        await page.RoomsAsync(2, Ct);

        // The second Dairy reading is from the future. Fish came last, so everything before it was handled.
        Assert.Equal([Dairy, Fish], page.Rooms);
    }

    [Fact]
    public async Task An_alarm_that_starts_or_ends_tells_which_alarm_changed()
    {
        using var browser = await LoggedInAsync();
        await using var page = await browser.OpenLiveAsync(Ct);
        var warm = new[] { -600, -360, -120, 0, 10 }
            .Select(seconds => new ReadingMessage(Dairy, TestSite.Start.AddSeconds(seconds), 7.0m))
            .ToList();

        await _site.Publisher.SendAsync(warm[0], Ct);
        foreach (var reading in warm.Skip(1))
        {
            await PublishAsync(reading);
        }

        await PublishAsync(new ReadingMessage(Dairy, TestSite.Start.AddSeconds(20), 4.0m));
        await page.AlarmsAsync(2, Ct);
        await page.RoomsAsync(6, Ct);

        // Started by the fourth reading, ended by the sixth. The others changed no alarm.
        var alarm = Assert.Single((await _site.RoomAsync(Dairy, Ct)).Alarms);
        Assert.Equal((TestSite.Start, TestSite.Start.AddSeconds(20)), (alarm.StartedAt, alarm.EndedAt));
        Assert.Equal([alarm.Id, alarm.Id], page.Alarms);
        Assert.Equal(Enumerable.Repeat(Dairy, 6), page.Rooms);
    }

    [Fact]
    public async Task A_room_that_goes_quiet_tells_its_alarm_and_the_room()
    {
        var server = _site.StartServer();
        await _site.Clock.NextTimerAsync(Ct);
        using var browser = new Browser(server);
        await browser.LogInAsync(Ct);
        await using var page = await browser.OpenLiveAsync(Ct);

        _site.Clock.Advance(AlarmRules.Silence);
        await page.AlarmsAsync(12, Ct);
        await page.RoomsAsync(12, Ct);

        await using var database = _site.Database();
        Assert.Equal(database.Alarms.Select(alarm => alarm.Id).Order().ToList(), page.Alarms.Order());
        Assert.Equal(Enumerable.Range(1, 12), page.Rooms.Order());
    }

    [Fact]
    public async Task A_confirmation_tells_which_alarm_changed_and_a_refused_one_tells_nothing()
    {
        using var browser = await LoggedInAsync();
        var first = await WarmAsync(Dairy);
        var second = await WarmAsync(Fish);
        await using var page = await browser.OpenLiveAsync(Ct);

        using var kept = await browser.PostAsync($"/api/alarms/{first}/confirm", new { note = "Door closed." }, Ct);
        using var again = await browser.PostAsync($"/api/alarms/{first}/confirm", new { note = "Once more." }, Ct);
        using var empty = await browser.PostAsync($"/api/alarms/{second}/confirm", new { note = "" }, Ct);
        using var unknown = await browser.PostAsync("/api/alarms/999/confirm", new { note = "A note" }, Ct);
        using var last = await browser.PostAsync($"/api/alarms/{second}/confirm", new { note = "Door closed." }, Ct);
        await page.AlarmsAsync(2, Ct);

        Assert.Equal(
            [HttpStatusCode.OK, HttpStatusCode.Conflict, HttpStatusCode.BadRequest, HttpStatusCode.NotFound, HttpStatusCode.OK],
            new[] { kept, again, empty, unknown, last }.Select(answer => answer.StatusCode));
        Assert.Equal([first, second], page.Alarms);
        Assert.Empty(page.Rooms);
    }

    [Fact]
    public async Task When_the_pages_cannot_be_told_the_reading_is_kept_and_the_next_one_is_taken()
    {
        _site.ReplaceServices = services => services.AddSingleton<IHubContext<LiveHub>, BrokenHub>();
        _site.StartServer();
        var first = new ReadingMessage(Dairy, TestSite.Start, 4.5m);
        var second = new ReadingMessage(Dairy, TestSite.Start.AddSeconds(10), 4.6m);

        await _site.Publisher.SendAsync(first, Ct);
        await PublishAsync(second);

        await _site.StoredAsync(first, Ct);
        await _site.StoredAsync(second, Ct);
        await Poll.UntilAsync(() => Task.FromResult(_site.Logs.Of<LiveUpdates>(LogLevel.Warning).Count == 2), Ct);
    }

    private async Task<Browser> LoggedInAsync()
    {
        var browser = new Browser(_site.StartServer());
        await browser.LogInAsync(Ct);
        return browser;
    }

    private async Task PublishAsync(ReadingMessage reading) =>
        Assert.Equal(MqttClientPublishReasonCode.Success, await _site.Publisher.PublishAsync(reading, Ct));

    /// <summary>An open temperature alarm, made with the room's own rules and not through the server.</summary>
    private async Task<int> WarmAsync(int roomId)
    {
        await _site.ChangeRoomAsync(
            roomId,
            room =>
            {
                foreach (var minute in new[] { -10, -6, -2, 0 })
                {
                    var at = TestSite.Start.AddMinutes(minute);
                    Assert.True(room.Record(new Reading(roomId, at, 20.0m), at).IsSuccess);
                }
            },
            Ct);
        return Assert.Single((await _site.RoomAsync(roomId, Ct)).Alarms).Id;
    }

    private sealed class BrokenHub : IHubContext<LiveHub>
    {
        public IHubClients Clients { get; } = new BrokenClients();

        public IGroupManager Groups => throw new NotSupportedException();
    }

    private sealed class BrokenClients : IHubClients, IClientProxy
    {
        public IClientProxy All => this;

        public IClientProxy AllExcept(IReadOnlyList<string> excludedConnectionIds) => this;

        public IClientProxy Client(string connectionId) => this;

        public IClientProxy Clients(IReadOnlyList<string> connectionIds) => this;

        public IClientProxy Group(string groupName) => this;

        public IClientProxy GroupExcept(string groupName, IReadOnlyList<string> excludedConnectionIds) => this;

        public IClientProxy Groups(IReadOnlyList<string> groupNames) => this;

        public IClientProxy User(string userId) => this;

        public IClientProxy Users(IReadOnlyList<string> userIds) => this;

        public Task SendCoreAsync(string method, object?[] args, CancellationToken cancellationToken = default) =>
            throw new IOException("The pages cannot be reached.");
    }
}
