using Life.Application.Common;
using Life.Application.Users;

namespace Life.Application.Workspaces;

public sealed class DeclineWorkspaceInvitation(
    IUserRepository users,
    IWorkspaceInvitationRepository invitations,
    IVerificationTokenService tokenService,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
{
    public async Task<InvitationOutcome> ExecuteAsync(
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

                        return rejection.Value;
                    }

                    invitation!.Decline(now);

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
