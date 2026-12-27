using ColdRoom.Collector;
using ColdRoom.Collector.Sensors;
using ColdRoom.Domain;
using ColdRoom.Infrastructure.Seeding;

namespace ColdRoom.Api.Tests;

public sealed class SeededLimitsTests
{
    private static readonly DateTimeOffset Start = new(2026, 3, 1, 8, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Every_shipped_sensor_has_a_seeded_room()
    {
        var sensors = Shipped.Collector().Sensors.Select(sensor => sensor.RoomId);

        Assert.Equal(sensors.Order(), SeedData.Rooms.Select(room => room.Id).Order());
    }

    [Fact]
    public void Every_limit_is_at_least_1_5_away_from_what_the_sensor_reads_around()
    {
        Assert.All(Shipped.Collector().Sensors, sensor =>
        {
            var room = SeedData.Rooms.Single(room => room.Id == sensor.RoomId);
            Assert.True(sensor.Around - room.LowestAllowed >= 1.5m, $"Room {room.Id} is too close to its lowest limit.");
            Assert.True(room.HighestAllowed - sensor.Around >= 1.5m, $"Room {room.Id} is too close to its highest limit.");
        });
    }

    [Fact]
    public async Task A_day_of_simulated_readings_stays_inside_the_limits_and_raises_no_alarm()
    {
        var sensors = new SimulatedSensorReader(new ChangingOptions<CollectorOptions>(Shipped.Collector()));
        var rooms = Rooms();

        var now = Start;
        for (var round = 0; round < 8640; round++)
        {
            now += TimeSpan.FromSeconds(10);
            foreach (var room in rooms)
            {
                var temperature = await sensors.ReadAsync(room.Id, CancellationToken.None);
                room.Record(new Reading(room.Id, now, temperature), now);
                room.CheckSilence(now);

                Assert.InRange(temperature, room.LowestAllowed, room.HighestAllowed);
                Assert.Null(room.OutsideSince);
            }
        }

        Assert.All(rooms, room => Assert.Empty(room.Alarms));
    }

    [Fact]
    public async Task Each_room_reads_above_its_highest_limit_when_it_is_the_warm_room()
    {
        foreach (var room in Rooms())
        {
            var options = Shipped.Collector();
            options.WarmRoomId = room.Id;
            var sensors = new SimulatedSensorReader(new ChangingOptions<CollectorOptions>(options));

            for (var round = 0; round < 1000; round++)
            {
                var temperature = await sensors.ReadAsync(room.Id, CancellationToken.None);
                Assert.True(temperature > room.HighestAllowed, $"Room {room.Id} read {temperature}.");
            }
        }
    }

    [Fact]
    public void The_seeded_rooms_are_the_12_of_the_warehouse()
    {
        var rooms = Rooms();

        Assert.Equal(Enumerable.Range(1, 12), rooms.Select(room => room.Id));
        Assert.Equal(12, rooms.Select(room => room.Name).Distinct().Count());
        Assert.Contains(rooms, room => room.HighestAllowed < 0);
        Assert.Contains(rooms, room => room.LowestAllowed > 0);
    }

    private static List<Room> Rooms() => SeedData.Rooms
        .Select(room => Room.Create(room.Id, room.Name, room.LowestAllowed, room.HighestAllowed, Start).Value)
        .ToList();
}
