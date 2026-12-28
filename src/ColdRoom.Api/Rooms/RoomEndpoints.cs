using ColdRoom.Api.Web;
using ColdRoom.Application.Readings;
using ColdRoom.Application.Rooms;
using Microsoft.AspNetCore.Http.HttpResults;

namespace ColdRoom.Api.Rooms;

public static class RoomEndpoints
{
    public static void MapRooms(this IEndpointRouteBuilder api)
    {
        var rooms = api.MapGroup("/rooms");
        rooms.MapGet("", ListAsync);
        rooms.MapGet("/{id:int}", GetAsync);

        // Up to 8640 readings. They hold only times and temperatures, no secret and nothing somebody typed.
        rooms.MapGet("/{id:int}/readings", ListReadingsAsync).AllowCompression();
    }

    private static async Task<Ok<IReadOnlyList<RoomResponse>>> ListAsync(
        ListRoomsHandler handler, CancellationToken cancellationToken) =>
        TypedResults.Ok(await handler.HandleAsync(cancellationToken));

    private static async Task<Results<Ok<RoomResponse>, NotFound>> GetAsync(
        int id, GetRoomHandler handler, CancellationToken cancellationToken) =>
        await handler.HandleAsync(id, cancellationToken) is { } room ? TypedResults.Ok(room) : TypedResults.NotFound();

    private static async Task<Results<Ok<IReadOnlyList<ReadingResponse>>, NotFound>> ListReadingsAsync(
        int id, DateTimeOffset? after, ListReadingsHandler handler, CancellationToken cancellationToken) =>
        await handler.HandleAsync(id, after, cancellationToken) is { } readings
            ? TypedResults.Ok(readings)
            : TypedResults.NotFound();
}
