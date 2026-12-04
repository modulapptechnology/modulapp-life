using Life.Domain.Audit;

namespace Life.Application.Audit;

public sealed record ListAuditEventsRequest(
    AuditAction? Action,
    AuditOutcome? Outcome,
    Guid? ActorUserId,
    DateTime? From,
    DateTime? To,
    int? Page,
    int? PageSize);
