using ColdRoom.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ColdRoom.Infrastructure.Configurations;

internal sealed class RoomConfiguration : IEntityTypeConfiguration<Room>
{
    public void Configure(EntityTypeBuilder<Room> builder)
    {
        // The id is the room number the sensors send.
        builder.Property(room => room.Id).ValueGeneratedNever();
        builder.Property(room => room.Name).HasMaxLength(100);
        builder.Property(room => room.LowestAllowed).HasPrecision(4, 1);
        builder.Property(room => room.HighestAllowed).HasPrecision(4, 1);
        builder.Property(room => room.CurrentTemperature).HasPrecision(4, 1);

        builder.HasMany(room => room.Alarms).WithOne().HasForeignKey(alarm => alarm.RoomId);
    }
}
