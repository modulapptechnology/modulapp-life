using Life.Application.Common;

namespace Life.Application.Workspaces;

public sealed class RevokeWorkspaceInvitation(
    IWorkspaceMembershipReader memberships,
    IWorkspaceInvitationRepository invitations,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
{
    public async Task<InvitationOutcome> ExecuteAsync(
        Guid actorId,
        Guid workspaceId,
        Guid invitationId,
        CancellationToken cancellationToken = default)
    {
        try
        {
            return await unitOfWork.ExecuteInTransactionAsync(
                async token =>
                {
                    var actorRole = await memberships.FindRoleAsync(workspaceId, actorId, token);
                    var invitation = await invitations.FindAsync(workspaceId, invitationId, token);

                    if (actorRole is null || invitation is null)
                    {
                        return InvitationOutcome.NotFound;
                    }

                    if (invitation.Role > actorRole)
                    {
                        return InvitationOutcome.InsufficientRole;
                    }

                    var now = timeProvider.GetUtcNow().UtcDateTime;

                    if (!invitation.CanBeAnswered(now))
                    {
                        invitation.ExpireIfDue(now);

                        return InvitationOutcome.InvitationUnavailable;
                    }

                    invitation.Revoke(now);

                    return InvitationOutcome.Succeeded;
                },
                cancellationToken);
        }
        catch (ConcurrencyConflictException)
        {
            return InvitationOutcome.InvitationUnavailable;
        }
    }
}
