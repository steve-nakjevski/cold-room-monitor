using System.Net;
using System.Text.Json;
using ColdRoom.Domain;
using ColdRoom.Infrastructure.Seeding;

namespace ColdRoom.Api.Tests;

/// <summary>
/// The alarms over HTTP. The alarms are made with the rules of the rooms, in the two hours
/// before the server's clock, which stays at 08:00.
/// </summary>
[Collection(ServerCollection.Name)]
public sealed class AlarmsTests(DatabaseFixture databases, BrokerFixture broker) : IAsyncDisposable
{
    private const int Dairy = 1;
    private const int Meat = 2;
    private const int Cheese = 3;
    private const int Fish = 4;
    private const decimal Warm = 20.0m;
    private const decimal Normal = 4.0m;

    private static readonly DateTimeOffset Begin = TestSite.Start.AddHours(-2);

    private readonly TestSite _site = new(databases, broker);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public ValueTask DisposeAsync() => _site.DisposeAsync();

    [Fact]
    public async Task Without_a_login_the_alarms_are_not_shown()
    {
        using var browser = new Browser(_site.StartServer());

        using var response = await browser.GetAsync("/api/alarms", Ct);

        await Problem.ReadAsync(response, HttpStatusCode.Unauthorized, Ct);
    }

    [Fact]
    public async Task Without_a_login_an_alarm_is_not_confirmed()
    {
        var server = _site.StartServer();
        var alarm = await WarmAsync(Dairy, 0);
        using var browser = new Browser(server);
        using var session = await browser.GetAsync("/api/auth/session", Ct);

        using var response = await browser.PostAsync($"/api/alarms/{alarm}/confirm", new { note = "A note" }, Ct);

        await Problem.ReadAsync(response, HttpStatusCode.Unauthorized, Ct);
        Assert.Null((await StoredAsync(Dairy, alarm)).ConfirmedAt);
    }

    [Fact]
    public async Task Without_the_antiforgery_token_an_alarm_is_not_confirmed()
    {
        using var browser = await LoggedInAsync();
        var alarm = await WarmAsync(Dairy, 0);

        using var response = await browser.PostWithoutTokenAsync(
            $"/api/alarms/{alarm}/confirm", new { note = "A note" }, Ct);

        await Problem.ReadAsync(response, HttpStatusCode.BadRequest, Ct);
        Assert.Null((await StoredAsync(Dairy, alarm)).ConfirmedAt);
    }

    [Fact]
    public async Task An_alarm_is_shown_with_its_room_its_type_and_its_times()
    {
        using var browser = await LoggedInAsync();
        var id = await WarmAsync(Dairy, 0);
        await NormalAsync(Dairy, 12);

        var alarm = Assert.Single((await browser.GetJsonAsync("/api/alarms", Ct)).EnumerateArray());

        Assert.Equal(id, alarm.GetProperty("id").GetInt32());
        Assert.Equal(Dairy, alarm.GetProperty("roomId").GetInt32());
        Assert.Equal("Dairy", alarm.GetProperty("roomName").GetString());
        Assert.Equal("temperature", alarm.GetProperty("type").GetString());
        Assert.Equal(Begin.AddMinutes(10), alarm.GetProperty("startedAt").GetDateTimeOffset());
        Assert.Equal(Begin.AddMinutes(12), alarm.GetProperty("endedAt").GetDateTimeOffset());
        Assert.Equal(JsonValueKind.Null, alarm.GetProperty("confirmedAt").ValueKind);
        Assert.Equal(JsonValueKind.Null, alarm.GetProperty("confirmedBy").ValueKind);
        Assert.Equal(JsonValueKind.Null, alarm.GetProperty("note").ValueKind);
    }

    [Fact]
    public async Task The_list_shows_newest_first_every_alarm_that_has_not_ended_or_is_not_confirmed()
    {
        using var browser = await LoggedInAsync();
        var (endedOnly, open, confirmedOnly, _, noData) = await FiveAlarmsAsync();

        var alarms = await browser.GetJsonAsync("/api/alarms", Ct);

        Assert.Equal([confirmedOnly, open, noData, endedOnly], Ids(alarms));
        Assert.Equal("noData", alarms[2].GetProperty("type").GetString());
        Assert.Equal(Begin.AddMinutes(17), alarms[2].GetProperty("startedAt").GetDateTimeOffset());
    }

    [Fact]
    public async Task The_closed_list_shows_only_the_alarms_that_have_ended_and_are_confirmed()
    {
        using var browser = await LoggedInAsync();
        var (_, _, _, closed, _) = await FiveAlarmsAsync();

        var alarms = await browser.GetJsonAsync("/api/alarms?closed=true", Ct);

        var alarm = Assert.Single(alarms.EnumerateArray());
        Assert.Equal(closed, alarm.GetProperty("id").GetInt32());
        Assert.Equal("Cheese", alarm.GetProperty("roomName").GetString());
        Assert.Equal("jonas@example.com", alarm.GetProperty("confirmedBy").GetString());
        Assert.Equal("Checked.", alarm.GetProperty("note").GetString());
    }

    [Fact]
    public async Task The_closed_list_stops_at_the_newest_100()
    {
        using var browser = await LoggedInAsync();
        await _site.ChangeRoomAsync(
            Dairy,
            room =>
            {
                // A quiet time of 5 minutes and then a fresh reading, 101 times: 101 no data alarms that have ended.
                for (var round = 0; round <= 100; round++)
                {
                    var at = Begin.AddDays(-30).AddMinutes(6 * round);
                    room.Record(new Reading(Dairy, at, Normal), at);
                    room.CheckSilence(at.AddMinutes(5));
                }

                var last = Begin.AddDays(-30).AddMinutes(6 * 101);
                room.Record(new Reading(Dairy, last, Normal), last);
                foreach (var alarm in room.Alarms)
                {
                    Assert.True(alarm.Confirm("jonas@example.com", "Checked.", TestSite.Start).IsSuccess);
                }
            },
            Ct);
        var newestFirst = (await _site.RoomAsync(Dairy, Ct)).Alarms
            .OrderByDescending(alarm => alarm.StartedAt)
            .Select(alarm => alarm.Id)
            .ToList();
        Assert.Equal(101, newestFirst.Count);

        var alarms = await browser.GetJsonAsync("/api/alarms?closed=true", Ct);

        Assert.Equal(newestFirst.Take(100), Ids(alarms));
    }

    [Fact]
    public async Task Confirming_an_alarm_keeps_who_did_it_when_and_the_note()
    {
        using var browser = await LoggedInAsync();
        var id = await WarmAsync(Dairy, 0);

        using var response = await browser.PostAsync(
            $"/api/alarms/{id}/confirm", new { note = "  Door was open. I closed it.  " }, Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var alarm = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct)).RootElement;
        Assert.Equal(id, alarm.GetProperty("id").GetInt32());
        Assert.Equal(TestSite.Start, alarm.GetProperty("confirmedAt").GetDateTimeOffset());
        Assert.Equal(Browser.Maria, alarm.GetProperty("confirmedBy").GetString());
        Assert.Equal("Door was open. I closed it.", alarm.GetProperty("note").GetString());
        var stored = await StoredAsync(Dairy, id);
        Assert.Equal(
            (TestSite.Start, Browser.Maria, "Door was open. I closed it."),
            (stored.ConfirmedAt, stored.ConfirmedBy, stored.Note));
    }

    [Fact]
    public async Task A_confirmed_alarm_stays_in_the_list_until_it_ends()
    {
        using var browser = await LoggedInAsync();
        var id = await WarmAsync(Dairy, 0);
        using var confirmed = await browser.PostAsync($"/api/alarms/{id}/confirm", new { note = "On my way." }, Ct);

        var whileOpen = await browser.GetJsonAsync("/api/alarms", Ct);
        await NormalAsync(Dairy, 12);

        Assert.Equal([id], Ids(whileOpen));
        Assert.Empty(Ids(await browser.GetJsonAsync("/api/alarms", Ct)));
        Assert.Equal([id], Ids(await browser.GetJsonAsync("/api/alarms?closed=true", Ct)));
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{"note":null}""")]
    [InlineData("""{"note":""}""")]
    [InlineData("""{"note":"   "}""")]
    public async Task A_confirmation_without_a_note_is_refused(string body)
    {
        using var browser = await LoggedInAsync();
        var id = await WarmAsync(Dairy, 0);

        using var response = await browser.PostAsync(
            $"/api/alarms/{id}/confirm", JsonSerializer.Deserialize<JsonElement>(body), Ct);

        var problem = await Problem.ReadAsync(response, HttpStatusCode.BadRequest, Ct);
        Assert.Equal("alarm.note_required", problem.GetProperty("code").GetString());
        Assert.Null((await StoredAsync(Dairy, id)).ConfirmedAt);
    }

    [Fact]
    public async Task A_note_of_500_characters_is_kept_and_one_of_501_is_refused()
    {
        using var browser = await LoggedInAsync();
        var first = await WarmAsync(Dairy, 0);
        var second = await WarmAsync(Fish, 0);

        using var kept = await browser.PostAsync($"/api/alarms/{first}/confirm", new { note = new string('a', 500) }, Ct);
        using var refused = await browser.PostAsync(
            $"/api/alarms/{second}/confirm", new { note = new string('a', 501) }, Ct);

        Assert.Equal(HttpStatusCode.OK, kept.StatusCode);
        var problem = await Problem.ReadAsync(refused, HttpStatusCode.BadRequest, Ct);
        Assert.Equal("alarm.note_too_long", problem.GetProperty("code").GetString());
        Assert.Null((await StoredAsync(Fish, second)).ConfirmedAt);
    }

    [Fact]
    public async Task A_second_confirmation_gets_409_and_the_first_one_stays()
    {
        var server = _site.StartServer();
        using var maria = new Browser(server);
        using var jonas = new Browser(server);
        await maria.LogInAsync(Ct);
        using var login = await jonas.TryLogInAsync(SeedData.UserEmails[1], SeedData.DemoPassword, Ct);
        var id = await WarmAsync(Dairy, 0);
        using var first = await maria.PostAsync($"/api/alarms/{id}/confirm", new { note = "The first note" }, Ct);

        using var second = await jonas.PostAsync($"/api/alarms/{id}/confirm", new { note = "The second note" }, Ct);

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        var problem = await Problem.ReadAsync(second, HttpStatusCode.Conflict, Ct);
        Assert.Equal("alarm.already_confirmed", problem.GetProperty("code").GetString());
        var stored = await StoredAsync(Dairy, id);
        Assert.Equal((Browser.Maria, "The first note"), (stored.ConfirmedBy, stored.Note));
    }

    [Fact]
    public async Task Of_two_confirmations_sent_at_the_same_moment_one_gets_200_and_the_other_409()
    {
        var server = _site.StartServer();
        using var maria = new Browser(server);
        using var jonas = new Browser(server);
        await maria.LogInAsync(Ct);
        using var login = await jonas.TryLogInAsync(SeedData.UserEmails[1], SeedData.DemoPassword, Ct);
        var id = await WarmAsync(Dairy, 0);

        var answers = await Task.WhenAll(
            maria.PostAsync($"/api/alarms/{id}/confirm", new { note = "Maria was here." }, Ct),
            jonas.PostAsync($"/api/alarms/{id}/confirm", new { note = "Jonas was here." }, Ct));

        Assert.Equal(
            [HttpStatusCode.OK, HttpStatusCode.Conflict],
            answers.Select(answer => answer.StatusCode).Order());
        var winner = answers[0].StatusCode == HttpStatusCode.OK
            ? (Browser.Maria, "Maria was here.")
            : (SeedData.UserEmails[1], "Jonas was here.");
        var stored = await StoredAsync(Dairy, id);
        Assert.Equal(winner, (stored.ConfirmedBy, stored.Note));
    }

    [Theory]
    [InlineData("/api/alarms/999/confirm")]
    [InlineData("/api/alarms/abc/confirm")]
    public async Task Confirming_an_alarm_that_does_not_exist_is_not_found(string path)
    {
        using var browser = await LoggedInAsync();

        using var response = await browser.PostAsync(path, new { note = "A note" }, Ct);

        await Problem.ReadAsync(response, HttpStatusCode.NotFound, Ct);
    }

    [Fact]
    public async Task A_confirmation_without_a_body_is_refused_without_telling_why_in_detail()
    {
        using var browser = await LoggedInAsync();
        var id = await WarmAsync(Dairy, 0);

        using var response = await browser.PostAsync($"/api/alarms/{id}/confirm", null, Ct);

        await Problem.ReadAsync(response, HttpStatusCode.BadRequest, Ct);
        Assert.DoesNotContain("Exception", await response.Content.ReadAsStringAsync(Ct));
        Assert.Null((await StoredAsync(Dairy, id)).ConfirmedAt);
    }

    private static IEnumerable<int> Ids(JsonElement alarms) =>
        alarms.EnumerateArray().Select(alarm => alarm.GetProperty("id").GetInt32());

    private async Task<Browser> LoggedInAsync()
    {
        var browser = new Browser(_site.StartServer());
        await browser.LogInAsync(Ct);
        return browser;
    }

    /// <summary>
    /// Dairy: ended, not confirmed. Fish: open. Meat: open and confirmed. Cheese: ended and confirmed.
    /// Dairy again: quiet since its last reading, so a no data alarm from minute 17.
    /// </summary>
    private async Task<(int EndedOnly, int Open, int ConfirmedOnly, int Closed, int NoData)> FiveAlarmsAsync()
    {
        var endedOnly = await WarmAsync(Dairy, 0);
        await NormalAsync(Dairy, 12);
        var open = await WarmAsync(Fish, 20);
        var confirmedOnly = await WarmAsync(Meat, 40);
        await ConfirmAsync(Meat, confirmedOnly);
        var closed = await WarmAsync(Cheese, 60);
        await NormalAsync(Cheese, 72);
        await ConfirmAsync(Cheese, closed);
        await _site.ChangeRoomAsync(Dairy, room => room.CheckSilence(Begin.AddMinutes(80)), Ct);
        var noData = (await _site.RoomAsync(Dairy, Ct)).Alarms.Single(alarm => alarm.Type == AlarmType.NoData).Id;

        return (endedOnly, open, confirmedOnly, closed, noData);
    }

    /// <summary>Four warm readings over 10 minutes. The alarm starts 10 minutes after <paramref name="minute"/>.</summary>
    private async Task<int> WarmAsync(int roomId, int minute)
    {
        foreach (var later in new[] { 0, 4, 8, 10 })
        {
            await RecordAsync(roomId, minute + later, Warm);
        }

        return (await _site.RoomAsync(roomId, Ct)).Alarms.Single(alarm => alarm.Type == AlarmType.Temperature && alarm.IsOpen).Id;
    }

    private Task NormalAsync(int roomId, int minute) => RecordAsync(roomId, minute, Normal);

    private Task RecordAsync(int roomId, int minute, decimal temperature) =>
        _site.ChangeRoomAsync(
            roomId,
            room => Assert.True(
                room.Record(new Reading(roomId, Begin.AddMinutes(minute), temperature), Begin.AddMinutes(minute)).IsSuccess),
            Ct);

    private Task ConfirmAsync(int roomId, int alarmId) =>
        _site.ChangeRoomAsync(
            roomId,
            room => Assert.True(
                room.Alarms.Single(alarm => alarm.Id == alarmId).Confirm("jonas@example.com", "Checked.", TestSite.Start).IsSuccess),
            Ct);

    private async Task<Alarm> StoredAsync(int roomId, int alarmId) =>
        (await _site.RoomAsync(roomId, Ct)).Alarms.Single(alarm => alarm.Id == alarmId);
}
