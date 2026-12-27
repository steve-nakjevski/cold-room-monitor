using ColdRoom.Collector.Sensors;

namespace ColdRoom.Collector.Tests;

public sealed class SimulatedSensorReaderTests
{
    private const int ReadingsPerDay = 24 * 60 * 6;

    [Fact]
    public async Task A_reading_has_one_decimal_place()
    {
        var reader = Reader(seed: 1);

        for (var i = 0; i < 100; i++)
        {
            var temperature = await reader.ReadAsync(1, TestContext.Current.CancellationToken);

            Assert.Equal(Math.Round(temperature, 1), temperature);
        }
    }

    [Theory]
    [InlineData(1, "4.0")]
    [InlineData(9, "-20.0")]
    public async Task Readings_stay_within_one_degree_of_the_sensors_temperature_for_a_whole_day(int roomId, string around)
    {
        var expected = decimal.Parse(around, System.Globalization.CultureInfo.InvariantCulture);
        var reader = Reader(seed: 1);

        for (var i = 0; i < ReadingsPerDay; i++)
        {
            var temperature = await reader.ReadAsync(roomId, TestContext.Current.CancellationToken);

            Assert.InRange(temperature, expected - 1.0m, expected + 1.0m);
        }
    }

    [Fact]
    public async Task Readings_move_from_one_reading_to_the_next()
    {
        var reader = Reader(seed: 1);

        var readings = await Read(reader, roomId: 1, count: 100);

        Assert.True(readings.Distinct().Count() > 5);
    }

    [Fact]
    public async Task The_same_seed_gives_the_same_readings()
    {
        var first = await Read(Reader(seed: 7), roomId: 1, count: 100);
        var second = await Read(Reader(seed: 7), roomId: 1, count: 100);

        Assert.Equal(first, second);
    }

    [Fact]
    public async Task Another_seed_gives_other_readings()
    {
        var first = await Read(Reader(seed: 7), roomId: 1, count: 100);
        var second = await Read(Reader(seed: 8), roomId: 1, count: 100);

        Assert.NotEqual(first, second);
    }

    [Fact]
    public async Task The_warm_room_reads_eight_degrees_warmer()
    {
        var normal = await Read(Reader(seed: 1), roomId: 1, count: 100);
        var warm = await Read(Reader(seed: 1, warmRoom: 1), roomId: 1, count: 100);

        Assert.Equal(normal.Select(temperature => temperature + 8.0m), warm);
    }

    [Fact]
    public async Task The_other_rooms_stay_as_they_are_while_one_room_is_warm()
    {
        var normal = await Read(Reader(seed: 1), roomId: 9, count: 100);
        var besideWarm = await Read(Reader(seed: 1, warmRoom: 1), roomId: 9, count: 100);

        Assert.Equal(normal, besideWarm);
    }

    [Fact]
    public async Task A_room_can_be_made_warm_and_normal_again_while_the_reader_runs()
    {
        var normal = await Read(Reader(seed: 1), roomId: 1, count: 3);
        var settings = new ChangingOptions<CollectorOptions>(Settings(seed: 1));
        var reader = new SimulatedSensorReader(settings);

        var first = await reader.ReadAsync(1, TestContext.Current.CancellationToken);
        settings.CurrentValue = Settings(seed: 1, warmRoom: 1);
        var second = await reader.ReadAsync(1, TestContext.Current.CancellationToken);
        settings.CurrentValue = Settings(seed: 1);
        var third = await reader.ReadAsync(1, TestContext.Current.CancellationToken);

        Assert.Equal([normal[0], normal[1] + 8.0m, normal[2]], [first, second, third]);
    }

    [Fact]
    public async Task A_room_without_a_sensor_cannot_be_read()
    {
        var reader = Reader(seed: 1);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => reader.ReadAsync(5, TestContext.Current.CancellationToken));
    }

    private static SimulatedSensorReader Reader(int seed, int? warmRoom = null) =>
        new(new ChangingOptions<CollectorOptions>(Settings(seed, warmRoom)));

    private static CollectorOptions Settings(int seed, int? warmRoom = null) => new()
    {
        Seed = seed,
        WarmRoomId = warmRoom,
        Sensors =
        [
            new SensorOptions { RoomId = 1, Around = 4.0m },
            new SensorOptions { RoomId = 9, Around = -20.0m },
        ],
    };

    private static async Task<List<decimal>> Read(SimulatedSensorReader reader, int roomId, int count)
    {
        var readings = new List<decimal>();
        for (var i = 0; i < count; i++)
        {
            readings.Add(await reader.ReadAsync(roomId, TestContext.Current.CancellationToken));
        }

        return readings;
    }
}
