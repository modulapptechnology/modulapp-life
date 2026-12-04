namespace Life.Application.Tasks;

public sealed record TaskPage(IReadOnlyList<TaskResponse> Items, int Page, int PageSize, int TotalCount);
