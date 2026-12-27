using Microsoft.EntityFrameworkCore;

namespace ColdRoom.Application.Rooms;

public sealed class ListRoomsHandler(IAppDbContext db)
{
    public async Task<IReadOnlyList<RoomResponse>> HandleAsync(CancellationToken cancellationToken) =>
        await db.Rooms.AsNoTracking().OrderBy(room => room.Id).ToResponses().ToListAsync(cancellationToken);
}
