using Life.Domain.Workspaces;

namespace Life.Application.Workspaces;

public interface IWorkspaceInvitationRepository
{
    Task<WorkspaceInvitation?> FindAsync(
        Guid workspaceId,
        Guid invitationId,
        CancellationToken cancellationToken = default);

    Task<WorkspaceInvitation?> FindByHashAsync(
        string tokenHash,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<WorkspaceInvitation>> ListPendingAsync(
        Guid workspaceId,
        string email,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<WorkspaceInvitation>> ListByWorkspaceAsync(
        Guid workspaceId,
        CancellationToken cancellationToken = default);

    void Add(WorkspaceInvitation invitation);
}
