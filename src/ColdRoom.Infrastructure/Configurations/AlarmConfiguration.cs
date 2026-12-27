using ColdRoom.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ColdRoom.Infrastructure.Configurations;

internal sealed class AlarmConfiguration : IEntityTypeConfiguration<Alarm>
{
    public void Configure(EntityTypeBuilder<Alarm> builder)
    {
        builder.Property(alarm => alarm.Type).HasConversion<string>().HasMaxLength(20);
        builder.Property(alarm => alarm.ConfirmedBy).HasMaxLength(256);
        builder.Property(alarm => alarm.Note).HasMaxLength(Alarm.MaxNoteLength);

        // One open alarm of each type for a room, also when two writers get it wrong.
        builder.HasIndex(alarm => new { alarm.RoomId, alarm.Type })
            .IsUnique()
            .HasFilter("\"EndedAt\" IS NULL");
    }
}
