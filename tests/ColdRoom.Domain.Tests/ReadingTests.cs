using System.Globalization;

namespace ColdRoom.Domain.Tests;

public sealed class ReadingTests
{
    [Theory]
    [InlineData("4.25", "4.3")]
    [InlineData("4.24", "4.2")]
    [InlineData("-18.25", "-18.3")]
    public void A_reading_keeps_one_decimal_place(string given, string kept)
    {
        var reading = new Reading(4, DateTimeOffset.UnixEpoch, Decimal(given));

        Assert.Equal(Decimal(kept), reading.Temperature);
    }

    [Fact]
    public void A_reading_keeps_its_measured_time_in_utc()
    {
        var measuredAt = new DateTimeOffset(2026, 1, 1, 13, 0, 0, TimeSpan.FromHours(1));

        var reading = new Reading(4, measuredAt, 5.0m);

        Assert.Equal(measuredAt, reading.MeasuredAt);
        Assert.Equal(TimeSpan.Zero, reading.MeasuredAt.Offset);
    }

    private static decimal Decimal(string text) => decimal.Parse(text, CultureInfo.InvariantCulture);
}
