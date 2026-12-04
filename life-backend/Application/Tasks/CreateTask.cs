using Life.Application.Common;
using Life.Application.Workspaces;
using Life.Domain.Tasks;
using Life.Domain.Workspaces;

namespace Life.Application.Tasks;

public sealed class CreateTask(
    IWorkspaceRepository workspaces,
    ITaskRepository tasks,
    IUnitOfWork unitOfWork)
{
    public async Task<CreateTaskResult> ExecuteAsync(
        Guid authorId,
        Guid workspaceId,
        CreateTaskRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        return await unitOfWork.ExecuteInTransactionAsync(
            async token =>
            {
                var workspace = await workspaces.FindAsync(workspaceId, token);

                if (workspace is null)
                {
                    return new CreateTaskResult(CreateTaskOutcome.WorkspaceNotFound, null);
                }

                if (workspace.Status == WorkspaceStatus.Archived)
                {
                    return new CreateTaskResult(CreateTaskOutcome.WorkspaceArchived, null);
                }

                var task = new TaskItem
                {
                    Title = request.Title.Trim(),
                    Description = string.IsNullOrWhiteSpace(request.Description)
                        ? null
                        : request.Description.Trim(),
                    Status = TaskItemStatus.Todo,
                    Priority = request.Priority ?? TaskItemPriority.Medium,
                    PlannedAt = ToUtc(request.PlannedAt),
                    DueAt = ToUtc(request.DueAt),
                    WorkspaceId = workspaceId,
                    AuthorId = authorId,
                };

                tasks.Add(task);

                return new CreateTaskResult(CreateTaskOutcome.Created, new CreateTaskResponse(task.Id));
            },
            cancellationToken);
    }

    private static DateTime? ToUtc(DateTime? value)
    {
        return value?.Kind switch
        {
            null => null,
            DateTimeKind.Local => value.Value.ToUniversalTime(),
            _ => DateTime.SpecifyKind(value.Value, DateTimeKind.Utc),
        };
    }
}
