using System.Globalization;
using System.Text.Json;

namespace ColdRoom.Domain.Tests;

// Runs the cases in tests/alarm-cases.json. Times in the file are minutes:seconds from the start.
// A step is a reading that arrives and is accepted or refused, or a check for silence.
public sealed class AlarmCaseTests
{
    private static readonly DateTimeOffset Start = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private static readonly Dictionary<string, AlarmCase> Cases = JsonSerializer
        .Deserialize<List<AlarmCase>>(
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "alarm-cases.json")), JsonOptions)!
        .ToDictionary(alarmCase => alarmCase.Name);

    public static TheoryData<string> Names() => [.. Cases.Keys];

    [Theory]
    [MemberData(nameof(Names))]
    public void Case(string name)
    {
        var alarmCase = Cases[name];
        var room = Room.Create(1, "Test room", alarmCase.Room.Lowest, alarmCase.Room.Highest, Start).Value;

        foreach (var step in alarmCase.Steps)
        {
            if (step.Check)
            {
                room.CheckSilence(Time(step.At));
                continue;
            }

            var reading = new Reading(room.Id, Time(step.Measured ?? step.At), step.Reading!.Value);
            var result = room.Record(reading, Time(step.At));
            Assert.Equal(step.Refused ? Errors.ReadingFromTheFuture : null, result.Error);
        }

        Assert.Equal(alarmCase.Expect.CurrentTemperature, room.CurrentTemperature);
        Assert.Equal(
            alarmCase.Expect.Alarms.Select(alarm =>
                $"{alarm.Type} {alarm.StartedAt} {alarm.EndedAt ?? "open"}"),
            room.Alarms.OrderBy(alarm => alarm.StartedAt).Select(alarm =>
                $"{JsonNamingPolicy.CamelCase.ConvertName(alarm.Type.ToString())} {Text(alarm.StartedAt)} {(alarm.EndedAt is { } endedAt ? Text(endedAt) : "open")}"));
    }

    private static DateTimeOffset Time(string text) =>
        Start + TimeSpan.ParseExact(text, @"mm\:ss", CultureInfo.InvariantCulture);

    private static string Text(DateTimeOffset time) =>
        (time - Start).ToString(@"mm\:ss", CultureInfo.InvariantCulture);

    private sealed record AlarmCase(string Name, CaseRoom Room, List<Step> Steps, Expectation Expect);

    private sealed record CaseRoom(decimal Lowest, decimal Highest);

    private sealed record Step(string At, string? Measured, decimal? Reading, bool Check, bool Refused);

    private sealed record Expectation(decimal? CurrentTemperature, List<ExpectedAlarm> Alarms);

    private sealed record ExpectedAlarm(string Type, string StartedAt, string? EndedAt);
}
