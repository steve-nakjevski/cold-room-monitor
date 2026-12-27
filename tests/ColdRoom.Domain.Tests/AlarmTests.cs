namespace ColdRoom.Domain.Tests;

public sealed class AlarmTests
{
    private static readonly DateTimeOffset Start = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Confirming_keeps_the_time_the_name_and_the_note()
    {
        var alarm = OpenAlarm();

        var result = alarm.Confirm("Maya Olsen", " Closed the door and checked the stock. ", Minute(12));

        Assert.True(result.IsSuccess);
        Assert.Equal(Minute(12), alarm.ConfirmedAt);
        Assert.Equal("Maya Olsen", alarm.ConfirmedBy);
        Assert.Equal("Closed the door and checked the stock.", alarm.Note);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void A_confirmation_without_a_note_is_refused(string note)
    {
        var alarm = OpenAlarm();

        var result = alarm.Confirm("Maya Olsen", note, Minute(12));

        Assert.Equal(Errors.AlarmNoteRequired, result.Error);
        Assert.Null(alarm.ConfirmedAt);
        Assert.Null(alarm.ConfirmedBy);
        Assert.Null(alarm.Note);
    }

    [Fact]
    public void A_note_of_500_characters_is_accepted()
    {
        var alarm = OpenAlarm();

        var result = alarm.Confirm("Maya Olsen", new string('a', 500), Minute(12));

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public void A_note_over_500_characters_is_refused()
    {
        var alarm = OpenAlarm();

        var result = alarm.Confirm("Maya Olsen", new string('a', 501), Minute(12));

        Assert.Equal(Errors.AlarmNoteTooLong, result.Error);
        Assert.Null(alarm.ConfirmedAt);
    }

    [Fact]
    public void A_second_confirmation_is_refused_and_the_first_one_stays()
    {
        var alarm = OpenAlarm();
        alarm.Confirm("Maya Olsen", "Closed the door.", Minute(12));

        var result = alarm.Confirm("Tom Berg", "Moved the stock.", Minute(13));

        Assert.Equal(Errors.AlarmAlreadyConfirmed, result.Error);
        Assert.Equal(Minute(12), alarm.ConfirmedAt);
        Assert.Equal("Maya Olsen", alarm.ConfirmedBy);
        Assert.Equal("Closed the door.", alarm.Note);
    }

    [Fact]
    public void An_alarm_that_has_not_ended_can_be_confirmed_and_stays_open()
    {
        var alarm = OpenAlarm();

        var result = alarm.Confirm("Maya Olsen", "Called the technician.", Minute(12));

        Assert.True(result.IsSuccess);
        Assert.True(alarm.IsOpen);
        Assert.Null(alarm.EndedAt);
    }

    [Theory]
    [InlineData(false, false, false)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(true, true, true)]
    public void An_alarm_is_closed_only_when_it_has_ended_and_is_confirmed(bool ended, bool confirmed, bool closed)
    {
        var alarm = ended ? EndedAlarm() : OpenAlarm();
        if (confirmed)
        {
            alarm.Confirm("Maya Olsen", "Closed the door.", Minute(12));
        }

        Assert.Equal(closed, alarm.IsClosed);
    }

    [Fact]
    public void A_confirmation_needs_the_name_of_the_person()
    {
        var alarm = OpenAlarm();

        Assert.Throws<ArgumentException>(() => alarm.Confirm(" ", "Closed the door.", Minute(12)));
    }

    private static Alarm OpenAlarm() => Assert.Single(WarmRoom().Alarms);

    private static Alarm EndedAlarm()
    {
        var room = WarmRoom();
        room.Record(new Reading(room.Id, Minute(11), 5.0m), Minute(11));
        return Assert.Single(room.Alarms);
    }

    // Ten minutes above the limit, so the room has one open temperature alarm.
    private static Room WarmRoom()
    {
        var room = Room.Create(4, "Dairy", 2.0m, 8.0m, Start).Value;
        foreach (var minute in new[] { 0, 4, 8, 10 })
        {
            room.Record(new Reading(room.Id, Minute(minute), 9.0m), Minute(minute));
        }

        return room;
    }

    private static DateTimeOffset Minute(int minute) => Start.AddMinutes(minute);
}
