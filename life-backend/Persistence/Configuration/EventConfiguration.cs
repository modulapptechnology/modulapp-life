using Life.Domain.Agenda;
using Life.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Life.Persistence.Configuration;

public class EventConfiguration : IEntityTypeConfiguration<Event>
{
    public const string TableName = "Events";

    public const int TitleMaxLength = 300;

    public const int DescriptionMaxLength = 4000;

    public const int TimeZoneMaxLength = 100;

    public const string WorkspaceStartAtIndexName = "IX_Events_WorkspaceId_StartAt";

    public const string WorkspaceEndAtIndexName = "IX_Events_WorkspaceId_EndAt";

    public static readonly string DatesCheckConstraintName = $"CK_{TableName}_Dates";

    public void Configure(EntityTypeBuilder<Event> builder)
    {
        builder.ToTable(TableName, table => table.HasCheckConstraint(
            DatesCheckConstraintName,
            "\"EndAt\" >= \"StartAt\""));
        builder.Property(calendarEvent => calendarEvent.Title).IsRequired().HasMaxLength(TitleMaxLength);
        builder.Property(calendarEvent => calendarEvent.Description).HasMaxLength(DescriptionMaxLength);
        builder.Property(calendarEvent => calendarEvent.StartAt).IsRequired();
        builder.Property(calendarEvent => calendarEvent.EndAt).IsRequired();
        builder.Property(calendarEvent => calendarEvent.IsAllDay).IsRequired();
        builder.Property(calendarEvent => calendarEvent.TimeZone).IsRequired().HasMaxLength(TimeZoneMaxLength);
        builder.HasOne(calendarEvent => calendarEvent.Workspace)
            .WithMany()
            .HasForeignKey(calendarEvent => calendarEvent.WorkspaceId)
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(calendarEvent => calendarEvent.Author)
            .WithMany()
            .HasForeignKey(calendarEvent => calendarEvent.AuthorId)
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(calendarEvent => calendarEvent.UpdatedById)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(calendarEvent => calendarEvent.DeletedById)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(calendarEvent => new { calendarEvent.WorkspaceId, calendarEvent.StartAt })
            .HasDatabaseName(WorkspaceStartAtIndexName);
        builder.HasIndex(calendarEvent => new { calendarEvent.WorkspaceId, calendarEvent.EndAt })
            .HasDatabaseName(WorkspaceEndAtIndexName);
        builder.HasIndex(calendarEvent => calendarEvent.AuthorId);
        builder.HasIndex(calendarEvent => calendarEvent.UpdatedById);
        builder.HasIndex(calendarEvent => calendarEvent.DeletedById);
    }
}
