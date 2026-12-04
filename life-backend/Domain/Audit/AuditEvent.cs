using Life.Domain.Users;
using Life.Domain.Workspaces;

namespace Life.Domain.Audit;

public class AuditEvent
{
    public const int CorrelationIdMaxLength = 64;

    public Guid Id { get; init; }

    public DateTime OccurredAt { get; init; }

    public Guid? ActorUserId { get; init; }

    public User? Actor { get; init; }

    public AuditAction Action { get; init; }

    public AuditResourceType ResourceType { get; init; }

    public Guid? ResourceId { get; init; }

    public Guid? WorkspaceId { get; init; }

    public Workspace? Workspace { get; init; }

    public AuditOutcome Outcome { get; init; }

    public string? CorrelationId { get; init; }
}
