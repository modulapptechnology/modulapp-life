namespace Life.Application.Audit;

public sealed class ListAuditEvents(IAuditEventRepository events)
{
    public Task<AuditEventPage> ExecuteAsync(
        Guid workspaceId,
        ListAuditEventsRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        return events.ListAsync(workspaceId, request, cancellationToken);
    }
}
