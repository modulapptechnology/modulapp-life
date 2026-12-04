using Life.Application.Audit;
using Life.Application.Common;
using Life.Domain.Audit;
using Life.Domain.Workspaces;

namespace Life.Application.Workspaces;

public sealed class ArchiveWorkspace(IWorkspaceRepository workspaces, IUnitOfWork unitOfWork, IAuditLog audit)
{
    public async Task<WorkspaceChangeOutcome> ExecuteAsync(
        Guid userId,
        Guid workspaceId,
        CancellationToken cancellationToken = default)
    {
        try
        {
            return await unitOfWork.ExecuteInTransactionAsync(
                async token =>
                {
                    var workspace = await workspaces.FindAsync(workspaceId, token);

                    if (workspace is null)
                    {
                        return WorkspaceChangeOutcome.NotFound;
                    }

                    workspace.Status = WorkspaceStatus.Archived;
                    audit.Record(new AuditEntry(
                        AuditAction.WorkspaceArchived,
                        AuditResourceType.Workspace,
                        workspaceId,
                        userId,
                        workspaceId,
                        AuditOutcome.Succeeded));

                    return WorkspaceChangeOutcome.Succeeded;
                },
                cancellationToken);
        }
        catch (ConcurrencyConflictException)
        {
            return WorkspaceChangeOutcome.VersionConflict;
        }
    }
}
