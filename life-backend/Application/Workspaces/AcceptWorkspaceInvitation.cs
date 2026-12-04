using Life.Application.Common;
using Life.Application.Users;
using Life.Domain.Workspaces;

namespace Life.Application.Workspaces;

public sealed class AcceptWorkspaceInvitation(
    IUserRepository users,
    IWorkspaceInvitationRepository invitations,
    IWorkspaceMemberRepository members,
    IVerificationTokenService tokenService,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
{
    public async Task<AcceptWorkspaceInvitationResult> ExecuteAsync(
        Guid userId,
        InvitationAnswerRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var tokenHash = tokenService.Hash(request.Token);

        try
        {
            return await unitOfWork.ExecuteInTransactionAsync(
                async token =>
                {
                    var user = await users.FindByIdAsync(userId, token);
                    var invitation = await invitations.FindByHashAsync(tokenHash, token);
                    var now = timeProvider.GetUtcNow().UtcDateTime;
                    var rejection = InvitationAnswerRules.Check(user, invitation, now);

                    if (rejection is not null)
                    {
                        invitation?.ExpireIfDue(now);

                        return new AcceptWorkspaceInvitationResult(rejection.Value);
                    }

                    if (await members.FindAsync(invitation!.WorkspaceId, userId, token) is null)
                    {
                        members.Add(new WorkspaceMember
                        {
                            WorkspaceId = invitation.WorkspaceId,
                            UserId = userId,
                            Role = invitation.Role,
                        });
                    }

                    invitation.Accept(now);

                    return new AcceptWorkspaceInvitationResult(InvitationOutcome.Succeeded, invitation.WorkspaceId);
                },
                cancellationToken);
        }
        catch (ConcurrencyConflictException)
        {
            return new AcceptWorkspaceInvitationResult(InvitationOutcome.InvitationUnavailable);
        }
    }
}
