using Life.Application.Audit;
using Life.Application.Tasks;
using Microsoft.EntityFrameworkCore;

namespace Life.Persistence.Audit;

public sealed class AuditEventRepository(LifeDbContext context) : IAuditEventRepository
{
    public async Task<AuditEventPage> ListAsync(
        Guid workspaceId,
        ListAuditEventsRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var page = request.Page ?? 1;
        var pageSize = request.PageSize ?? ListAuditEventsRequestValidator.DefaultPageSize;
        var from = TaskDates.ToUtc(request.From);
        var to = TaskDates.ToUtc(request.To);
        var events = context.AuditEvents
            .AsNoTracking()
            .Where(auditEvent => auditEvent.WorkspaceId == workspaceId)
            .Where(auditEvent => request.Action == null || auditEvent.Action == request.Action)
            .Where(auditEvent => request.Outcome == null || auditEvent.Outcome == request.Outcome)
            .Where(auditEvent => request.ActorUserId == null || auditEvent.ActorUserId == request.ActorUserId)
            .Where(auditEvent => from == null || auditEvent.OccurredAt >= from)
            .Where(auditEvent => to == null || auditEvent.OccurredAt <= to);
        var totalCount = await events.CountAsync(cancellationToken);
        var items = await events
            .OrderByDescending(auditEvent => auditEvent.OccurredAt)
            .ThenBy(auditEvent => auditEvent.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(auditEvent => new AuditEventResponse(
                auditEvent.Id,
                auditEvent.OccurredAt,
                auditEvent.ActorUserId,
                auditEvent.Action,
                auditEvent.ResourceType,
                auditEvent.ResourceId,
                auditEvent.WorkspaceId,
                auditEvent.Outcome,
                auditEvent.CorrelationId))
            .ToListAsync(cancellationToken);

        return new AuditEventPage(items, page, pageSize, totalCount);
    }
}
