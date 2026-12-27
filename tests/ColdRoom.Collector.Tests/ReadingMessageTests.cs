using System.Text.Json;
using ColdRoom.Contracts;

namespace ColdRoom.Collector.Tests;

public sealed class ReadingMessageTests
{
    private static readonly DateTimeOffset MeasuredAt = new(2026, 1, 1, 0, 0, 10, TimeSpan.Zero);

    [Fact]
    public void A_reading_is_written_with_its_room_time_and_temperature()
    {
        var json = JsonSerializer.Serialize(new ReadingMessage(4, MeasuredAt, 5.4m), MessageJson.Options);

        Assert.Equal("""{"roomId":4,"measuredAt":"2026-01-01T00:00:10+00:00","temperature":5.4}""", json);
    }

    [Fact]
    public void A_written_reading_is_read_back_unchanged()
    {
        var message = new ReadingMessage(9, MeasuredAt, -18.3m);

        var json = JsonSerializer.Serialize(message, MessageJson.Options);

        Assert.Equal(message, JsonSerializer.Deserialize<ReadingMessage>(json, MessageJson.Options));
    }

    [Theory]
    [InlineData("""{"measuredAt":"2026-01-01T00:00:10+00:00","temperature":5.4}""")]
    [InlineData("""{"roomId":4,"temperature":5.4}""")]
    [InlineData("""{"roomId":4,"measuredAt":"2026-01-01T00:00:10+00:00"}""")]
    [InlineData("{}")]
    public void A_message_with_a_missing_field_is_refused(string json)
    {
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<ReadingMessage>(json, MessageJson.Options));
    }

    [Fact]
    public void Each_room_sends_to_its_own_topic()
    {
        Assert.Equal("coldroom/rooms/4/readings", Topics.Readings(4));
    }

    [Fact]
    public void One_subscription_covers_the_readings_of_all_rooms()
    {
        Assert.Equal("coldroom/rooms/+/readings", Topics.AllReadings);
    }
}
