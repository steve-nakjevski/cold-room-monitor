using ColdRoom.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ColdRoom.Infrastructure.Configurations;

internal sealed class ReadingConfiguration : IEntityTypeConfiguration<Reading>
{
    public void Configure(EntityTypeBuilder<Reading> builder)
    {
        // A reading that arrives twice has the same key, so it is stored once.
        builder.HasKey(reading => new { reading.RoomId, reading.MeasuredAt });
        builder.Property(reading => reading.Temperature).HasPrecision(4, 1);

        builder.HasOne<Room>().WithMany().HasForeignKey(reading => reading.RoomId);
    }
}
