using Life.Application.Workspaces;
using Life.Domain.Workspaces;
using Microsoft.EntityFrameworkCore;

namespace Life.Persistence;

public sealed class WorkspaceInvitationRepository(LifeDbContext context) : IWorkspaceInvitationRepository
{
    public Task<WorkspaceInvitation?> FindAsync(
        Guid workspaceId,
        Guid invitationId,
        CancellationToken cancellationToken = default)
    {
        return context.WorkspaceInvitations.SingleOrDefaultAsync(
            invitation => invitation.WorkspaceId == workspaceId && invitation.Id == invitationId,
            cancellationToken);
    }

    public Task<WorkspaceInvitation?> FindByHashAsync(
        string tokenHash,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(tokenHash);

        return context.WorkspaceInvitations
            .Include(invitation => invitation.Workspace)
            .SingleOrDefaultAsync(invitation => invitation.TokenHash == tokenHash, cancellationToken);
    }

    public async Task<IReadOnlyList<WorkspaceInvitation>> ListPendingAsync(
        Guid workspaceId,
        string email,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(email);

        return await context.WorkspaceInvitations
            .Where(invitation => invitation.WorkspaceId == workspaceId
                && invitation.Email == email
                && invitation.Status == InvitationStatus.Pending)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<WorkspaceInvitation>> ListByWorkspaceAsync(
        Guid workspaceId,
        CancellationToken cancellationToken = default)
    {
        return await context.WorkspaceInvitations
            .AsNoTracking()
            .Where(invitation => invitation.WorkspaceId == workspaceId)
            .OrderByDescending(invitation => invitation.CreatedAt)
            .ToListAsync(cancellationToken);
    }

    public void Add(WorkspaceInvitation invitation)
    {
        ArgumentNullException.ThrowIfNull(invitation);

        context.WorkspaceInvitations.Add(invitation);
    }
}
