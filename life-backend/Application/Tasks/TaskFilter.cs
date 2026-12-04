using Life.Domain.Tasks;

namespace Life.Application.Tasks;

public static class TaskFilter
{
    public static IQueryable<TaskItem> Apply(IQueryable<TaskItem> tasks, ListTasksRequest request)
    {
        ArgumentNullException.ThrowIfNull(tasks);
        ArgumentNullException.ThrowIfNull(request);

        var plannedFrom = TaskDates.ToUtc(request.PlannedFrom);
        var plannedTo = TaskDates.ToUtc(request.PlannedTo);
        var dueFrom = TaskDates.ToUtc(request.DueFrom);
        var dueTo = TaskDates.ToUtc(request.DueTo);

        return tasks
            .Where(task => request.Status == null || task.Status == request.Status)
            .Where(task => request.Priority == null || task.Priority == request.Priority)
            .Where(task => request.AssigneeId == null || task.AssigneeId == request.AssigneeId)
            .Where(task => plannedFrom == null || task.PlannedAt >= plannedFrom)
            .Where(task => plannedTo == null || task.PlannedAt <= plannedTo)
            .Where(task => dueFrom == null || task.DueAt >= dueFrom)
            .Where(task => dueTo == null || task.DueAt <= dueTo);
    }
}
