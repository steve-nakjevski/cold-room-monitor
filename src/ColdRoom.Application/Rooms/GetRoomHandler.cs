using Microsoft.EntityFrameworkCore;

namespace ColdRoom.Application.Rooms;

public sealed class GetRoomHandler(IAppDbContext db)
{
    public Task<RoomResponse?> HandleAsync(int id, CancellationToken cancellationToken) =>
        db.Rooms.AsNoTracking().Where(room => room.Id == id).ToResponses().SingleOrDefaultAsync(cancellationToken);
}
