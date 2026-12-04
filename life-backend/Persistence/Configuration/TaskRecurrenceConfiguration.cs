using Life.Domain.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Life.Persistence.Configuration;

public class TaskRecurrenceConfiguration : IEntityTypeConfiguration<TaskRecurrence>
{
    public const string TableName = "TaskRecurrences";

    public static readonly string FrequencyCheckConstraintName =
        EnumCheckConstraint.Name(TableName, nameof(TaskRecurrence.Frequency));

    public static readonly string IntervalCheckConstraintName =
        EnumCheckConstraint.Name(TableName, nameof(TaskRecurrence.Interval));

    public void Configure(EntityTypeBuilder<TaskRecurrence> builder)
    {
        builder.ToTable(TableName, table =>
        {
            table.HasCheckConstraint(
                FrequencyCheckConstraintName,
                EnumCheckConstraint.Sql<TaskRecurrenceFrequency>(nameof(TaskRecurrence.Frequency)));
            table.HasCheckConstraint(
                IntervalCheckConstraintName,
                $"\"{nameof(TaskRecurrence.Interval)}\" >= 1");
        });
        builder.Property(recurrence => recurrence.Frequency).IsRequired();
        builder.Property(recurrence => recurrence.Interval).IsRequired();
        builder.HasOne(recurrence => recurrence.Task)
            .WithOne(task => task.Recurrence)
            .HasForeignKey<TaskRecurrence>(recurrence => recurrence.TaskId)
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(recurrence => recurrence.TaskId)
            .IsUnique()
            .HasFilter("\"IsDeleted\" = false");
    }
}
