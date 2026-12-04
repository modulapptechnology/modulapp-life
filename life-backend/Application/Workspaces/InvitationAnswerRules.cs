using Life.Domain.Users;
using Life.Domain.Workspaces;

namespace Life.Application.Workspaces;

internal static class InvitationAnswerRules
{
    public static InvitationOutcome? Check(User? user, WorkspaceInvitation? invitation, DateTime now)
    {
        if (user is null || invitation is null)
        {
            return InvitationOutcome.NotFound;
        }

        if (!invitation.CanBeAnswered(now) || invitation.Workspace?.Status != WorkspaceStatus.Active)
        {
            return InvitationOutcome.InvitationUnavailable;
        }

        var matches = user.EmailVerifiedAt is not null
            && user.Status != UserStatus.Blocked
            && string.Equals(user.Email, invitation.Email, StringComparison.OrdinalIgnoreCase);

        return matches ? null : InvitationOutcome.EmailMismatch;
    }
}
