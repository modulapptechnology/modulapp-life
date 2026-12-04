using Life.Domain.Agenda;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Life.Persistence.Configuration;

public class EventTaskLinkConfiguration : IEntityTypeConfiguration<EventTaskLink>
{
    public const string TableName = "EventTaskLinks";

    public void Configure(EntityTypeBuilder<EventTaskLink> builder)
    {
        builder.ToTable(TableName);
        builder.HasOne(link => link.Event)
            .WithMany(calendarEvent => calendarEvent.TaskLinks)
            .HasForeignKey(link => link.EventId)
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(link => link.Task)
            .WithMany()
            .HasForeignKey(link => link.TaskId)
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(link => new { link.EventId, link.TaskId })
            .IsUnique()
            .HasFilter("\"IsDeleted\" = false");
        builder.HasIndex(link => link.TaskId);
    }
}
