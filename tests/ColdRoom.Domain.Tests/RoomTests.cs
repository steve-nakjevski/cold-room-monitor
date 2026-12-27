using System.Globalization;

namespace ColdRoom.Domain.Tests;

public sealed class RoomTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public void A_room_keeps_its_name_and_limits()
    {
        var result = Room.Create(4, " Dairy ", 2.0m, 8.0m, Now);

        Assert.True(result.IsSuccess);
        var room = result.Value;
        Assert.Equal(4, room.Id);
        Assert.Equal("Dairy", room.Name);
        Assert.Equal(2.0m, room.LowestAllowed);
        Assert.Equal(8.0m, room.HighestAllowed);
        Assert.Equal(Now, room.CreatedAt);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void A_room_without_a_name_is_refused(string name)
    {
        var result = Room.Create(4, name, 2.0m, 8.0m, Now);

        Assert.Equal(Errors.RoomNameRequired, result.Error);
    }

    [Theory]
    [InlineData("8.0", "8.0")]
    [InlineData("8.1", "8.0")]
    [InlineData("7.96", "8.04")]
    public void A_lowest_limit_equal_to_or_above_the_highest_is_refused(string lowest, string highest)
    {
        var result = Room.Create(4, "Dairy", Decimal(lowest), Decimal(highest), Now);

        Assert.Equal(Errors.RoomLimitsOutOfOrder, result.Error);
    }

    [Theory]
    [InlineData("4.25", "4.3")]
    [InlineData("4.24", "4.2")]
    [InlineData("-18.25", "-18.3")]
    public void Limits_keep_one_decimal_place(string given, string kept)
    {
        var room = Room.Create(4, "Dairy", -30.0m, Decimal(given), Now).Value;

        Assert.Equal(Decimal(kept), room.HighestAllowed);
    }

    private static decimal Decimal(string text) => decimal.Parse(text, CultureInfo.InvariantCulture);
}
