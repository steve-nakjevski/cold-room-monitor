using ColdRoom.Domain;
using Microsoft.EntityFrameworkCore;

namespace ColdRoom.Application;

public interface IAppDbContext
{
    DbSet<Room> Rooms { get; }

    DbSet<Reading> Readings { get; }

    DbSet<Alarm> Alarms { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken);
}
