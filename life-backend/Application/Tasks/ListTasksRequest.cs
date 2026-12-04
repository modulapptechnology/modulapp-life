using Life.Domain.Tasks;

namespace Life.Application.Tasks;

public sealed record ListTasksRequest(
    TaskItemStatus? Status,
    TaskItemPriority? Priority,
    Guid? AssigneeId,
    DateTime? PlannedFrom,
    DateTime? PlannedTo,
    DateTime? DueFrom,
    DateTime? DueTo,
    int? Page,
    int? PageSize);
