using Life.Application.Tasks;
using Life.Domain.Tasks;
using Microsoft.EntityFrameworkCore;

namespace Life.Persistence;

public sealed class TaskRepository(LifeDbContext context) : ITaskRepository
{
    public Task<TaskItem?> FindAsync(Guid workspaceId, Guid taskId, CancellationToken cancellationToken = default)
    {
        return context.Tasks.SingleOrDefaultAsync(
            task => task.Id == taskId && task.WorkspaceId == workspaceId,
            cancellationToken);
    }

    public Task<TaskResponse?> GetAsync(Guid workspaceId, Guid taskId, CancellationToken cancellationToken = default)
    {
        return context.Tasks
            .AsNoTracking()
            .Where(task => task.Id == taskId && task.WorkspaceId == workspaceId)
            .Select(TaskProjection.ToResponse)
            .SingleOrDefaultAsync(cancellationToken);
    }

    public async Task<TaskPage> ListAsync(
        Guid workspaceId,
        ListTasksRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var page = request.Page ?? 1;
        var pageSize = request.PageSize ?? ListTasksRequestValidator.DefaultPageSize;
        var tasks = TaskFilter.Apply(
            context.Tasks.AsNoTracking().Where(task => task.WorkspaceId == workspaceId),
            request);
        var totalCount = await tasks.CountAsync(cancellationToken);
        var items = await tasks
            .OrderByDescending(task => task.CreatedAt)
            .ThenBy(task => task.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(TaskProjection.ToResponse)
            .ToListAsync(cancellationToken);

        return new TaskPage(items, page, pageSize, totalCount);
    }

    public Task<bool> HasSubtasksAsync(Guid taskId, CancellationToken cancellationToken = default)
    {
        return context.Tasks.AnyAsync(task => task.ParentTaskId == taskId, cancellationToken);
    }

    public void Add(TaskItem task)
    {
        ArgumentNullException.ThrowIfNull(task);

        context.Tasks.Add(task);
    }

    public void Remove(TaskItem task)
    {
        ArgumentNullException.ThrowIfNull(task);

        context.Tasks.Remove(task);
    }
}
