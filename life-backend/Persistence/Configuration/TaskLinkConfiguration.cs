using Life.Domain.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Life.Persistence.Configuration;

public class TaskLinkConfiguration : IEntityTypeConfiguration<TaskLink>
{
    public const string TableName = "TaskLinks";

    public static readonly string TargetTypeCheckConstraintName =
        EnumCheckConstraint.Name(TableName, nameof(TaskLink.TargetType));

    public void Configure(EntityTypeBuilder<TaskLink> builder)
    {
        builder.ToTable(TableName, table => table.HasCheckConstraint(
            TargetTypeCheckConstraintName,
            EnumCheckConstraint.Sql<TaskLinkTarget>(nameof(TaskLink.TargetType))));
        builder.Property(link => link.TargetType).IsRequired();
        builder.Property(link => link.TargetId).IsRequired();
        builder.HasOne(link => link.Task)
            .WithMany(task => task.Links)
            .HasForeignKey(link => link.TaskId)
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(link => new { link.TaskId, link.TargetType, link.TargetId })
            .IsUnique()
            .HasFilter("\"IsDeleted\" = false");
        builder.HasIndex(link => new { link.TargetType, link.TargetId });
    }
}
