using Life.Domain.Tasks;
using Life.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Life.Persistence.Configuration;

public class TaskItemConfiguration : IEntityTypeConfiguration<TaskItem>
{
    public const string TableName = "Tasks";

    public const int TitleMaxLength = 300;

    public const int DescriptionMaxLength = 4000;

    public const string WorkspaceStatusIndexName = "IX_Tasks_WorkspaceId_Status";

    public const string WorkspaceDueAtIndexName = "IX_Tasks_WorkspaceId_DueAt";

    public const string WorkspacePlannedAtIndexName = "IX_Tasks_WorkspaceId_PlannedAt";

    public static readonly string StatusCheckConstraintName =
        EnumCheckConstraint.Name(TableName, nameof(TaskItem.Status));

    public static readonly string PriorityCheckConstraintName =
        EnumCheckConstraint.Name(TableName, nameof(TaskItem.Priority));

    public static readonly string DatesCheckConstraintName = $"CK_{TableName}_Dates";

    public static readonly string ParentCheckConstraintName = $"CK_{TableName}_Parent";

    public void Configure(EntityTypeBuilder<TaskItem> builder)
    {
        builder.ToTable(TableName, table =>
        {
            table.HasCheckConstraint(
                StatusCheckConstraintName,
                EnumCheckConstraint.Sql<TaskItemStatus>(nameof(TaskItem.Status)));
            table.HasCheckConstraint(
                PriorityCheckConstraintName,
                EnumCheckConstraint.Sql<TaskItemPriority>(nameof(TaskItem.Priority)));
            table.HasCheckConstraint(
                DatesCheckConstraintName,
                "\"PlannedAt\" IS NULL OR \"DueAt\" IS NULL OR \"DueAt\" >= \"PlannedAt\"");
            table.HasCheckConstraint(
                ParentCheckConstraintName,
                "\"ParentTaskId\" IS NULL OR \"ParentTaskId\" <> \"Id\"");
        });
        builder.Property(task => task.Title).IsRequired().HasMaxLength(TitleMaxLength);
        builder.Property(task => task.Description).HasMaxLength(DescriptionMaxLength);
        builder.Property(task => task.Status).IsRequired();
        builder.Property(task => task.Priority).IsRequired();
        builder.HasOne(task => task.Workspace)
            .WithMany()
            .HasForeignKey(task => task.WorkspaceId)
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(task => task.Author)
            .WithMany()
            .HasForeignKey(task => task.AuthorId)
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(task => task.UpdatedById)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(task => task.DeletedById)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(task => task.Assignee)
            .WithMany()
            .HasForeignKey(task => task.AssigneeId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(task => task.ParentTask)
            .WithMany(task => task.Subtasks)
            .HasForeignKey(task => task.ParentTaskId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(task => new { task.WorkspaceId, task.Status })
            .HasDatabaseName(WorkspaceStatusIndexName);
        builder.HasIndex(task => new { task.WorkspaceId, task.DueAt })
            .HasDatabaseName(WorkspaceDueAtIndexName);
        builder.HasIndex(task => new { task.WorkspaceId, task.PlannedAt })
            .HasDatabaseName(WorkspacePlannedAtIndexName);
        builder.HasIndex(task => task.AuthorId);
        builder.HasIndex(task => task.UpdatedById);
        builder.HasIndex(task => task.DeletedById);
        builder.HasIndex(task => task.AssigneeId);
        builder.HasIndex(task => task.ParentTaskId);
    }
}
