using Life.Application.Audit;
using Life.Domain.Audit;

namespace Life.Persistence.Audit;

public sealed class AuditLog(
    LifeDbContext context,
    ICorrelationIdAccessor correlation,
    TimeProvider timeProvider) : IAuditLog
{
    public void Record(AuditEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);

        context.AuditEvents.Add(new AuditEvent
        {
            OccurredAt = timeProvider.GetUtcNow().UtcDateTime,
            ActorUserId = entry.ActorUserId,
            Action = entry.Action,
            ResourceType = entry.ResourceType,
            ResourceId = entry.ResourceId,
            WorkspaceId = entry.WorkspaceId,
            Outcome = entry.Outcome,
            CorrelationId = correlation.CorrelationId,
        });
    }
}
