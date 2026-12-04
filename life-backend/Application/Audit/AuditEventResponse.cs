using Life.Domain.Audit;

namespace Life.Application.Audit;

public sealed record AuditEventResponse(
    Guid Id,
    DateTime OccurredAt,
    Guid? ActorUserId,
    AuditAction Action,
    AuditResourceType ResourceType,
    Guid? ResourceId,
    Guid? WorkspaceId,
    AuditOutcome Outcome,
    string? CorrelationId);
