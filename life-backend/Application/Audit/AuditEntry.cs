using Life.Domain.Audit;

namespace Life.Application.Audit;

public sealed record AuditEntry(
    AuditAction Action,
    AuditResourceType ResourceType,
    Guid? ResourceId,
    Guid? ActorUserId,
    Guid? WorkspaceId,
    AuditOutcome Outcome);
