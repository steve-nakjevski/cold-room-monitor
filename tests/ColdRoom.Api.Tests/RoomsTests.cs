using System.Net;
using System.Text.Json;
using ColdRoom.Domain;
using ColdRoom.Infrastructure.Seeding;

namespace ColdRoom.Api.Tests;

/// <summary>The seeded rooms over HTTP. Dairy is room 1 and allows 2.0 to 6.0.</summary>
[Collection(ServerCollection.Name)]
public sealed class RoomsTests(DatabaseFixture databases, BrokerFixture broker) : IAsyncDisposable
{
    private const int Dairy = 1;
    private const int Fish = 4;

    private readonly TestSite _site = new(databases, broker);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public ValueTask DisposeAsync() => _site.DisposeAsync();

    [Theory]
    [InlineData("/api/rooms")]
    [InlineData("/api/rooms/1")]
    [InlineData("/api/rooms/1/readings")]
    public async Task Without_a_login_nothing_about_the_rooms_is_shown(string path)
    {
        using var browser = new Browser(_site.StartServer());

        using var response = await browser.GetAsync(path, Ct);

        await Problem.ReadAsync(response, HttpStatusCode.Unauthorized, Ct);
    }

    [Fact]
    public async Task The_overview_lists_the_12_rooms_in_order_with_their_limits()
    {
        using var browser = await LoggedInAsync();

        var rooms = await browser.GetJsonAsync("/api/rooms", Ct);

        Assert.Equal(
            SeedData.Rooms,
            rooms.EnumerateArray().Select(room => new SeedRoom(
                room.GetProperty("id").GetInt32(),
                room.GetProperty("name").GetString()!,
                room.GetProperty("lowestAllowed").GetDecimal(),
                room.GetProperty("highestAllowed").GetDecimal())));
    }

    [Fact]
    public async Task A_room_that_never_sent_a_reading_has_no_temperature_and_the_state_no_data()
    {
        using var browser = await LoggedInAsync();

        var room = await DairyAsync(browser);

        Assert.Equal(JsonValueKind.Null, room.GetProperty("currentTemperature").ValueKind);
        Assert.Equal(JsonValueKind.Null, room.GetProperty("latestReadingAt").ValueKind);
        Assert.Equal("noData", room.GetProperty("state").GetString());
    }

    [Fact]
    public async Task A_room_inside_its_limits_is_normal_and_shows_its_newest_reading_with_one_decimal_place()
    {
        using var browser = await LoggedInAsync();
        await RecordAsync(TestSite.Start, 4.0m);

        var room = await DairyAsync(browser);

        Assert.Equal("normal", room.GetProperty("state").GetString());
        Assert.Equal("4.0", room.GetProperty("currentTemperature").GetRawText());
        Assert.Equal(TestSite.Start, room.GetProperty("latestReadingAt").GetDateTimeOffset());
    }

    [Theory]
    [InlineData("6.1")]
    [InlineData("1.9")]
    public async Task A_room_outside_its_limits_that_has_no_alarm_yet_is_outside_limits(string temperature)
    {
        using var browser = await LoggedInAsync();
        await RecordAsync(TestSite.Start, Parse(temperature));

        var room = await DairyAsync(browser);

        Assert.Equal("outsideLimits", room.GetProperty("state").GetString());
    }

    [Theory]
    [InlineData("6.0")]
    [InlineData("2.0")]
    public async Task A_room_exactly_on_a_limit_is_normal(string temperature)
    {
        using var browser = await LoggedInAsync();
        await RecordAsync(TestSite.Start, Parse(temperature));

        var room = await DairyAsync(browser);

        Assert.Equal("normal", room.GetProperty("state").GetString());
    }

    [Fact]
    public async Task A_room_with_an_open_temperature_alarm_is_in_alarm()
    {
        using var browser = await LoggedInAsync();
        await WarmForTenMinutesAsync();

        var room = await DairyAsync(browser);

        Assert.Equal("alarm", room.GetProperty("state").GetString());
    }

    [Fact]
    public async Task A_room_whose_alarm_has_ended_is_normal_again_also_before_somebody_confirms_it()
    {
        using var browser = await LoggedInAsync();
        await WarmForTenMinutesAsync();
        await RecordAsync(TestSite.Start.AddMinutes(11), 4.0m);

        var room = await DairyAsync(browser);

        Assert.Equal("normal", room.GetProperty("state").GetString());
    }

    [Fact]
    public async Task A_quiet_room_shows_no_data_before_its_open_alarm_and_keeps_its_last_temperature()
    {
        using var browser = await LoggedInAsync();
        await WarmForTenMinutesAsync();
        await _site.ChangeRoomAsync(Dairy, room => room.CheckSilence(TestSite.Start.AddMinutes(15)), Ct);

        var room = await DairyAsync(browser);

        Assert.Equal("noData", room.GetProperty("state").GetString());
        Assert.Equal("7.0", room.GetProperty("currentTemperature").GetRawText());
    }

    [Fact]
    public async Task A_room_that_sends_again_after_a_quiet_time_is_judged_by_its_reading_again()
    {
        using var browser = await LoggedInAsync();
        await RecordAsync(TestSite.Start, 4.0m);
        await _site.ChangeRoomAsync(Dairy, room => room.CheckSilence(TestSite.Start.AddMinutes(5)), Ct);
        await RecordAsync(TestSite.Start.AddMinutes(6), 4.0m);

        var room = await DairyAsync(browser);

        Assert.Equal("normal", room.GetProperty("state").GetString());
    }

    [Fact]
    public async Task One_room_is_fetched_by_its_number_in_the_same_shape_as_in_the_overview()
    {
        using var browser = await LoggedInAsync();
        await RecordAsync(TestSite.Start, 7.0m);

        var room = await browser.GetJsonAsync($"/api/rooms/{Dairy}", Ct);

        Assert.Equal((await DairyAsync(browser)).GetRawText(), room.GetRawText());
        Assert.Equal("Dairy", room.GetProperty("name").GetString());
        Assert.Equal("outsideLimits", room.GetProperty("state").GetString());
    }

    [Theory]
    [InlineData("/api/rooms/99")]
    [InlineData("/api/rooms/abc")]
    [InlineData("/api/rooms/99/readings")]
    public async Task A_room_that_does_not_exist_is_not_found(string path)
    {
        using var browser = await LoggedInAsync();

        using var response = await browser.GetAsync(path, Ct);

        await Problem.ReadAsync(response, HttpStatusCode.NotFound, Ct);
    }

    [Fact]
    public async Task The_readings_of_a_room_are_those_of_the_last_24_hours_oldest_first()
    {
        using var browser = await LoggedInAsync();
        var dayAgo = TestSite.Start.AddHours(-24);
        await _site.AddReadingsAsync(
            Ct,
            new Reading(Dairy, TestSite.Start, 4.2m),
            new Reading(Dairy, dayAgo.AddSeconds(-1), 3.0m),
            new Reading(Dairy, TestSite.Start.AddHours(-1), 4.0m),
            new Reading(Dairy, dayAgo, 3.5m),
            new Reading(Fish, TestSite.Start, 1.0m));

        var readings = await browser.GetJsonAsync($"/api/rooms/{Dairy}/readings", Ct);

        Assert.Equal(
            [(dayAgo, "3.5"), (TestSite.Start.AddHours(-1), "4.0"), (TestSite.Start, "4.2")],
            readings.EnumerateArray().Select(reading => (
                reading.GetProperty("measuredAt").GetDateTimeOffset(),
                reading.GetProperty("temperature").GetRawText())));
    }

    [Fact]
    public async Task A_room_without_readings_has_an_empty_list()
    {
        using var browser = await LoggedInAsync();

        var readings = await browser.GetJsonAsync($"/api/rooms/{Dairy}/readings", Ct);

        Assert.Equal(0, readings.GetArrayLength());
    }

    [Fact]
    public async Task With_a_time_only_the_readings_measured_after_it_are_listed()
    {
        using var browser = await LoggedInAsync();
        var known = TestSite.Start.AddSeconds(-20);
        await _site.AddReadingsAsync(
            Ct,
            new Reading(Dairy, known.AddSeconds(-10), 4.0m),
            new Reading(Dairy, known, 4.1m),
            new Reading(Dairy, known.AddSeconds(10), 4.2m),
            new Reading(Dairy, TestSite.Start, 4.3m),
            new Reading(Fish, TestSite.Start, 1.0m));

        var readings = await browser.GetJsonAsync($"/api/rooms/{Dairy}/readings?after={After(known)}", Ct);

        Assert.Equal(
            [(known.AddSeconds(10), "4.2"), (TestSite.Start, "4.3")],
            readings.EnumerateArray().Select(reading => (
                reading.GetProperty("measuredAt").GetDateTimeOffset(),
                reading.GetProperty("temperature").GetRawText())));
    }

    [Fact]
    public async Task With_the_time_of_the_newest_reading_the_list_is_empty()
    {
        using var browser = await LoggedInAsync();
        await _site.AddReadingsAsync(Ct, new Reading(Dairy, TestSite.Start, 4.3m));

        var readings = await browser.GetJsonAsync($"/api/rooms/{Dairy}/readings?after={After(TestSite.Start)}", Ct);

        Assert.Equal(0, readings.GetArrayLength());
    }

    [Fact]
    public async Task A_time_before_the_last_24_hours_does_not_show_older_readings()
    {
        using var browser = await LoggedInAsync();
        var dayAgo = TestSite.Start.AddHours(-24);
        await _site.AddReadingsAsync(
            Ct,
            new Reading(Dairy, dayAgo.AddSeconds(-1), 3.0m),
            new Reading(Dairy, dayAgo, 3.5m));

        var readings = await browser.GetJsonAsync(
            $"/api/rooms/{Dairy}/readings?after={After(dayAgo.AddHours(-1))}", Ct);

        Assert.Equal(
            [dayAgo],
            readings.EnumerateArray().Select(reading => reading.GetProperty("measuredAt").GetDateTimeOffset()));
    }

    [Theory]
    [InlineData("yesterday")]
    [InlineData("2026-13-45T25:00:00Z")]
    public async Task A_time_that_cannot_be_read_is_refused(string after)
    {
        using var browser = await LoggedInAsync();

        using var response = await browser.GetAsync($"/api/rooms/{Dairy}/readings?after={after}", Ct);

        await Problem.ReadAsync(response, HttpStatusCode.BadRequest, Ct);
    }

    [Fact]
    public async Task While_the_database_is_away_the_answer_is_a_problem_that_tells_nothing_about_the_failure()
    {
        using var browser = await LoggedInAsync();
        await databases.StopAsync(Ct);
        try
        {
            using var response = await browser.GetAsync("/api/rooms", Ct);

            await Problem.ReadAsync(response, HttpStatusCode.InternalServerError, Ct);
            var body = await response.Content.ReadAsStringAsync(Ct);
            Assert.DoesNotContain("Npgsql", body);
            Assert.DoesNotContain("Exception", body);
            Assert.DoesNotContain("   at ", body);
            Assert.DoesNotContain("127.0.0.1", body);
        }
        finally
        {
            await databases.StartAsync(Ct);
        }
    }

    private static decimal Parse(string temperature) =>
        decimal.Parse(temperature, System.Globalization.CultureInfo.InvariantCulture);

    private static string After(DateTimeOffset time) =>
        Uri.EscapeDataString(time.ToString("O", System.Globalization.CultureInfo.InvariantCulture));

    private static async Task<JsonElement> DairyAsync(Browser browser) =>
        (await browser.GetJsonAsync("/api/rooms", Ct)).EnumerateArray().Single(room => room.GetProperty("id").GetInt32() == Dairy);

    private async Task<Browser> LoggedInAsync()
    {
        var browser = new Browser(_site.StartServer());
        await browser.LogInAsync(Ct);
        return browser;
    }

    private Task RecordAsync(DateTimeOffset measuredAt, decimal temperature) =>
        _site.ChangeRoomAsync(
            Dairy, room => Assert.True(room.Record(new Reading(Dairy, measuredAt, temperature), measuredAt).IsSuccess), Ct);

    /// <summary>Readings of 7.0 at 08:00, 08:04, 08:08 and 08:10. The last one starts the alarm.</summary>
    private async Task WarmForTenMinutesAsync()
    {
        foreach (var minute in new[] { 0, 4, 8, 10 })
        {
            await RecordAsync(TestSite.Start.AddMinutes(minute), 7.0m);
        }

        Assert.Single((await _site.RoomAsync(Dairy, Ct)).Alarms, alarm => alarm.Type == AlarmType.Temperature && alarm.IsOpen);
    }
}
