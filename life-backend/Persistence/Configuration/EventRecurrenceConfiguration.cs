using Life.Domain.Agenda;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Life.Persistence.Configuration;

public class EventRecurrenceConfiguration : IEntityTypeConfiguration<EventRecurrence>
{
    public const string TableName = "EventRecurrences";

    public static readonly string FrequencyCheckConstraintName =
        EnumCheckConstraint.Name(TableName, nameof(EventRecurrence.Frequency));

    public static readonly string IntervalCheckConstraintName =
        EnumCheckConstraint.Name(TableName, nameof(EventRecurrence.Interval));

    public void Configure(EntityTypeBuilder<EventRecurrence> builder)
    {
        builder.ToTable(TableName, table =>
        {
            table.HasCheckConstraint(
                FrequencyCheckConstraintName,
                EnumCheckConstraint.Sql<EventRecurrenceFrequency>(nameof(EventRecurrence.Frequency)));
            table.HasCheckConstraint(
                IntervalCheckConstraintName,
                $"\"{nameof(EventRecurrence.Interval)}\" >= 1");
        });
        builder.Property(recurrence => recurrence.Frequency).IsRequired();
        builder.Property(recurrence => recurrence.Interval).IsRequired();
        builder.HasOne(recurrence => recurrence.Event)
            .WithOne(calendarEvent => calendarEvent.Recurrence)
            .HasForeignKey<EventRecurrence>(recurrence => recurrence.EventId)
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(recurrence => recurrence.EventId)
            .IsUnique()
            .HasFilter("\"IsDeleted\" = false");
    }
}
