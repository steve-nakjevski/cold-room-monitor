namespace ColdRoom.Domain;

public static class Errors
{
    public static readonly Error RoomNameRequired =
        new("room.name_required", "A room needs a name.");

    public static readonly Error RoomLimitsOutOfOrder =
        new("room.limits_out_of_order", "The lowest allowed temperature must be below the highest.");

    public static readonly Error ReadingFromTheFuture =
        new("reading.from_the_future", "The reading was measured more than 1 minute after it arrived.");
}
