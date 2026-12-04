namespace Life.Application.Audit;

public interface IAuditEventRepository
{
    Task<AuditEventPage> ListAsync(
        Guid workspaceId,
        ListAuditEventsRequest request,
        CancellationToken cancellationToken = default);
}
