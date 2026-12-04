namespace Life.Application.Tasks;

public sealed class ListTasks(ITaskRepository tasks)
{
    public Task<TaskPage> ExecuteAsync(
        Guid workspaceId,
        ListTasksRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        return tasks.ListAsync(workspaceId, request, cancellationToken);
    }
}
