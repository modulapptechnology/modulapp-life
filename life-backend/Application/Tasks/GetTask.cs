namespace Life.Application.Tasks;

public sealed class GetTask(ITaskRepository tasks)
{
    public Task<TaskResponse?> ExecuteAsync(
        Guid workspaceId,
        Guid taskId,
        CancellationToken cancellationToken = default)
    {
        return tasks.GetAsync(workspaceId, taskId, cancellationToken);
    }
}
