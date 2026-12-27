using ColdRoom.Domain;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace ColdRoom.Infrastructure.Seeding;

/// <summary>Adds the demo rooms and users that are missing. What is already there stays as it is.</summary>
internal sealed class Seeder(AppDbContext db, UserManager<IdentityUser> users, TimeProvider clock)
{
    public async Task SeedAsync(CancellationToken cancellationToken)
    {
        var existing = await db.Rooms.Select(room => room.Id).ToListAsync(cancellationToken);
        var now = clock.GetUtcNow();
        foreach (var room in SeedData.Rooms.Where(room => !existing.Contains(room.Id)))
        {
            db.Rooms.Add(Room.Create(room.Id, room.Name, room.LowestAllowed, room.HighestAllowed, now).Value);
        }

        await db.SaveChangesAsync(cancellationToken);

        foreach (var email in SeedData.UserEmails)
        {
            if (await users.FindByNameAsync(email) is not null)
            {
                continue;
            }

            var created = await users.CreateAsync(
                new IdentityUser { UserName = email, Email = email, EmailConfirmed = true },
                SeedData.DemoPassword);
            if (!created.Succeeded)
            {
                throw new InvalidOperationException(
                    $"The demo user {email} was not created: {string.Join(" ", created.Errors.Select(error => error.Description))}");
            }
        }
    }
}
