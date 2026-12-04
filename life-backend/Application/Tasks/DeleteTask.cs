using Life.Application.Audit;
using Life.Application.Common;
using Life.Application.Workspaces;
using Life.Domain.Audit;
using Life.Domain.Workspaces;

namespace Life.Application.Tasks;

public sealed class DeleteTask(
    IWorkspaceRepository workspaces,
    ITaskRepository tasks,
    IUnitOfWork unitOfWork,
    IAuditLog audit)
{
    public async Task<TaskChangeOutcome> ExecuteAsync(
        Guid userId,
        Guid workspaceId,
        Guid taskId,
        CancellationToken cancellationToken = default)
    {
        try
        {
            return await unitOfWork.ExecuteInTransactionAsync(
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

                    if (await tasks.HasSubtasksAsync(taskId, token))
                    {
                        return TaskChangeOutcome.HasSubtasks;
                    }

                    task.DeletedById = userId;
                    tasks.Remove(task);
                    audit.Record(new AuditEntry(
                        AuditAction.TaskDeleted,
                        AuditResourceType.Task,
                        taskId,
                        userId,
                        workspaceId,
                        AuditOutcome.Succeeded));

                    return TaskChangeOutcome.Succeeded;
                },
                cancellationToken);
        }
        catch (ConcurrencyConflictException)
        {
            return TaskChangeOutcome.VersionConflict;
        }
    }
}
