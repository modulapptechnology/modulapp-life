using Life.Application.Common;
using Life.Application.Workspaces;
using Life.Domain.Workspaces;

namespace Life.Application.Tasks;

public sealed class UpdateTask(
    IWorkspaceRepository workspaces,
    ITaskRepository tasks,
    IUnitOfWork unitOfWork)
{
    public async Task<UpdateTaskResult> ExecuteAsync(
        Guid userId,
        Guid workspaceId,
        Guid taskId,
        UpdateTaskRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        TaskChangeOutcome outcome;

        try
        {
            outcome = await unitOfWork.ExecuteInTransactionAsync(
                async token =>
                {
                    var task = await tasks.FindAsync(workspaceId, taskId, token);

                    if (task is null)
                    {
                        return TaskChangeOutcome.NotFound;
                    }

                    var workspace = await workspaces.FindAsync(workspaceId, token);

                    if (workspace is null)
                    {
                        return TaskChangeOutcome.NotFound;
                    }

                    if (workspace.Status == WorkspaceStatus.Archived)
                    {
                        return TaskChangeOutcome.WorkspaceArchived;
                    }

                    if (request.RowVersion != RowVersionToken.Format(task.RowVersion))
                    {
                        return TaskChangeOutcome.VersionConflict;
                    }

                    task.Title = request.Title.Trim();
                    task.Description = string.IsNullOrWhiteSpace(request.Description)
                        ? null
                        : request.Description.Trim();
                    task.Priority = request.Priority;
                    task.PlannedAt = TaskDates.ToUtc(request.PlannedAt);
                    task.DueAt = TaskDates.ToUtc(request.DueAt);
                    task.UpdatedById = userId;

                    return TaskChangeOutcome.Succeeded;
                },
                cancellationToken);
        }
        catch (ConcurrencyConflictException)
        {
            outcome = TaskChangeOutcome.VersionConflict;
        }

        if (outcome != TaskChangeOutcome.Succeeded)
        {
            return new UpdateTaskResult(outcome, null);
        }

        var updated = await tasks.GetAsync(workspaceId, taskId, cancellationToken);

        return updated is null
            ? new UpdateTaskResult(TaskChangeOutcome.NotFound, null)
            : new UpdateTaskResult(TaskChangeOutcome.Succeeded, updated);
    }
}
