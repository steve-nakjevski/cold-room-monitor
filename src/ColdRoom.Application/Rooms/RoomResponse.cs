using ColdRoom.Domain;

namespace ColdRoom.Application.Rooms;

/// <summary>What the overview shows for a room. When more than one fits, the later one wins.</summary>
public enum RoomState
{
    Normal,
    OutsideLimits,
    Alarm,
    NoData,
}

public sealed record RoomResponse(
    int Id,
    string Name,
    decimal LowestAllowed,
    decimal HighestAllowed,
    decimal? CurrentTemperature,
    DateTimeOffset? LatestReadingAt,
    RoomState State);

internal static class RoomQueries
{
    public static IQueryable<RoomResponse> ToResponses(this IQueryable<Room> rooms) =>
        rooms.Select(room => new RoomResponse(
            room.Id,
            room.Name,
            room.LowestAllowed,
            room.HighestAllowed,
            room.CurrentTemperature,
            room.LatestReadingAt,
            room.LatestReadingAt == null || room.Alarms.Any(alarm => alarm.Type == AlarmType.NoData && alarm.EndedAt == null)
                ? RoomState.NoData
                : room.Alarms.Any(alarm => alarm.Type == AlarmType.Temperature && alarm.EndedAt == null)
                    ? RoomState.Alarm
                    : room.CurrentTemperature < room.LowestAllowed || room.CurrentTemperature > room.HighestAllowed
                        ? RoomState.OutsideLimits
                        : RoomState.Normal));
}
