using Life.Domain.Tasks;

namespace Life.Application.Tasks;

public interface ITaskRepository
{
    Task<TaskItem?> FindAsync(Guid workspaceId, Guid taskId, CancellationToken cancellationToken = default);

    Task<TaskResponse?> GetAsync(Guid workspaceId, Guid taskId, CancellationToken cancellationToken = default);

    Task<TaskPage> ListAsync(
        Guid workspaceId,
        ListTasksRequest request,
        CancellationToken cancellationToken = default);

    Task<bool> HasSubtasksAsync(Guid taskId, CancellationToken cancellationToken = default);

    void Add(TaskItem task);

    void Remove(TaskItem task);
}
