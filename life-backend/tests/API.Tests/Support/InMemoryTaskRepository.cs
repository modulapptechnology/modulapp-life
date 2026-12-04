using Life.Application.Tasks;
using Life.Domain.Tasks;

namespace Life.API.Tests.Support;

public sealed class InMemoryTaskRepository : ITaskRepository
{
    private readonly List<TaskItem> _tasks = [];

    public IReadOnlyList<TaskItem> Tasks => _tasks;

    public Task<TaskItem?> FindAsync(Guid workspaceId, Guid taskId, CancellationToken cancellationToken = default)
    {
        return Task.FromResult(Active().SingleOrDefault(task => task.Id == taskId && task.WorkspaceId == workspaceId));
    }

    public Task<TaskResponse?> GetAsync(Guid workspaceId, Guid taskId, CancellationToken cancellationToken = default)
    {
        var task = Active().Where(task => task.Id == taskId && task.WorkspaceId == workspaceId);

        return Task.FromResult(task.Select(TaskProjection.ToResponse.Compile()).SingleOrDefault());
    }

    public Task<TaskPage> ListAsync(
        Guid workspaceId,
        ListTasksRequest request,
        CancellationToken cancellationToken = default)
    {
        var page = request.Page ?? 1;
        var pageSize = request.PageSize ?? ListTasksRequestValidator.DefaultPageSize;
        var filtered = TaskFilter.Apply(Active().Where(task => task.WorkspaceId == workspaceId).AsQueryable(), request)
            .ToList();
        var items = filtered
            .OrderByDescending(task => task.CreatedAt)
            .ThenBy(task => task.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(TaskProjection.ToResponse.Compile())
            .ToList();

        return Task.FromResult(new TaskPage(items, page, pageSize, filtered.Count));
    }

    public Task<bool> HasSubtasksAsync(Guid taskId, CancellationToken cancellationToken = default)
    {
        return Task.FromResult(Active().Any(task => task.ParentTaskId == taskId));
    }

    public void Add(TaskItem task)
    {
        task.Id = Guid.NewGuid();
        _tasks.Add(task);
    }

    public void Remove(TaskItem task)
    {
        task.IsDeleted = true;
        task.DeletedAt = DateTime.UtcNow;
    }

    private IEnumerable<TaskItem> Active()
    {
        return _tasks.Where(task => !task.IsDeleted);
    }
}
