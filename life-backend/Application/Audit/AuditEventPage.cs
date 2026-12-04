namespace Life.Application.Audit;

public sealed record AuditEventPage(
    IReadOnlyList<AuditEventResponse> Items,
    int Page,
    int PageSize,
    int TotalCount);
