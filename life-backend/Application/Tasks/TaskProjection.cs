using System.Linq.Expressions;
using Life.Application.Common;
using Life.Domain.Tasks;

namespace Life.Application.Tasks;

public static class TaskProjection
{
    public static readonly Expression<Func<TaskItem, TaskResponse>> ToResponse = task => new TaskResponse(
        task.Id,
        task.Title,
        task.Description,
        task.Status,
        task.Priority,
        task.PlannedAt,
        task.DueAt,
        task.AuthorId,
        task.AssigneeId,
        task.ParentTaskId,
        task.CreatedAt,
        task.UpdatedAt,
        RowVersionToken.Format(task.RowVersion));
}
