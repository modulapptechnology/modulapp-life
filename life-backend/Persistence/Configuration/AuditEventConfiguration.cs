using Life.Domain.Audit;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Life.Persistence.Configuration;

public class AuditEventConfiguration : IEntityTypeConfiguration<AuditEvent>
{
    public const string TableName = "AuditEvents";

    public static readonly string ActionCheckConstraintName =
        EnumCheckConstraint.Name(TableName, nameof(AuditEvent.Action));

    public static readonly string ResourceTypeCheckConstraintName =
        EnumCheckConstraint.Name(TableName, nameof(AuditEvent.ResourceType));

    public static readonly string OutcomeCheckConstraintName =
        EnumCheckConstraint.Name(TableName, nameof(AuditEvent.Outcome));

    public void Configure(EntityTypeBuilder<AuditEvent> builder)
    {
        builder.ToTable(TableName, table =>
        {
            table.HasCheckConstraint(
                ActionCheckConstraintName,
                EnumCheckConstraint.Sql<AuditAction>(nameof(AuditEvent.Action)));
            table.HasCheckConstraint(
                ResourceTypeCheckConstraintName,
                EnumCheckConstraint.Sql<AuditResourceType>(nameof(AuditEvent.ResourceType)));
            table.HasCheckConstraint(
                OutcomeCheckConstraintName,
                EnumCheckConstraint.Sql<AuditOutcome>(nameof(AuditEvent.Outcome)));
        });
        builder.HasKey(auditEvent => auditEvent.Id);
        builder.Property(auditEvent => auditEvent.Id).ValueGeneratedOnAdd();
        builder.Property(auditEvent => auditEvent.OccurredAt).IsRequired();
        builder.Property(auditEvent => auditEvent.Action).IsRequired();
        builder.Property(auditEvent => auditEvent.ResourceType).IsRequired();
        builder.Property(auditEvent => auditEvent.Outcome).IsRequired();
        builder.Property(auditEvent => auditEvent.CorrelationId).HasMaxLength(AuditEvent.CorrelationIdMaxLength);
        builder.HasOne(auditEvent => auditEvent.Actor)
            .WithMany()
            .HasForeignKey(auditEvent => auditEvent.ActorUserId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(auditEvent => auditEvent.Workspace)
            .WithMany()
            .HasForeignKey(auditEvent => auditEvent.WorkspaceId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(auditEvent => new { auditEvent.WorkspaceId, auditEvent.OccurredAt });
        builder.HasIndex(auditEvent => auditEvent.ActorUserId);
        builder.HasIndex(auditEvent => new { auditEvent.Action, auditEvent.OccurredAt });
    }
}
