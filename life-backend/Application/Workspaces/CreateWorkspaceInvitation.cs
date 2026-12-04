using System.Globalization;
using Life.Application.Common;
using Life.Application.Email;
using Life.Application.Users;
using Life.Domain.Workspaces;
using Microsoft.Extensions.Logging;

namespace Life.Application.Workspaces;

public sealed class CreateWorkspaceInvitation(
    IWorkspaceMembershipReader memberships,
    IWorkspaceRepository workspaces,
    IWorkspaceMemberRepository members,
    IWorkspaceInvitationRepository invitations,
    IUserRepository users,
    IVerificationTokenService tokenService,
    IEmailSender emailSender,
    IUnitOfWork unitOfWork,
    WorkspaceInvitationOptions options,
    TimeProvider timeProvider,
    ILogger<CreateWorkspaceInvitation> logger)
{
    public async Task<CreateWorkspaceInvitationResult> ExecuteAsync(
        Guid actorId,
        Guid workspaceId,
        CreateWorkspaceInvitationRequest request,
        string? locale = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var email = request.Email.Trim();
        var token = tokenService.Create();
        var now = timeProvider.GetUtcNow().UtcDateTime;
        var invitation = new WorkspaceInvitation
        {
            WorkspaceId = workspaceId,
            Email = email,
            Role = request.Role,
            TokenHash = token.Hash,
            ExpiresAt = now.Add(options.TokenLifetime),
        };
        var message = new InvitationMessage();

        var rejection = await unitOfWork.ExecuteInTransactionAsync(
            async innerToken =>
            {
                var actorRole = await memberships.FindRoleAsync(workspaceId, actorId, innerToken);
                var workspace = await workspaces.FindAsync(workspaceId, innerToken);

                if (actorRole is null || workspace is null)
                {
                    return InvitationOutcome.NotFound;
                }

                if (workspace.Status != WorkspaceStatus.Active)
                {
                    return InvitationOutcome.WorkspaceArchived;
                }

                if (request.Role > actorRole)
                {
                    return InvitationOutcome.InsufficientRole;
                }

                var invitee = await users.FindByEmailAsync(email, innerToken);

                if (invitee is not null && await members.FindAsync(workspaceId, invitee.Id, innerToken) is not null)
                {
                    return InvitationOutcome.AlreadyMember;
                }

                foreach (var pending in await invitations.ListPendingAsync(workspaceId, email, innerToken))
                {
                    if (pending.CanBeAnswered(now))
                    {
                        pending.Revoke(now);
                    }
                    else
                    {
                        pending.ExpireIfDue(now);
                    }
                }

                invitations.Add(invitation);
                message.WorkspaceName = workspace.Name;
                message.InviterName = (await users.FindByIdAsync(actorId, innerToken))?.Name ?? string.Empty;
                message.Locale = invitee?.Locale ?? locale;

                return InvitationOutcome.Succeeded;
            },
            cancellationToken);

        if (rejection != InvitationOutcome.Succeeded)
        {
            return new CreateWorkspaceInvitationResult(rejection);
        }

        await SendEmailAsync(invitation, token, message, cancellationToken);

        return new CreateWorkspaceInvitationResult(
            InvitationOutcome.Succeeded,
            WorkspaceInvitationSummary.From(invitation, now));
    }

    private async Task SendEmailAsync(
        WorkspaceInvitation invitation,
        VerificationToken token,
        InvitationMessage message,
        CancellationToken cancellationToken)
    {
        try
        {
            var days = (int)Math.Ceiling(options.TokenLifetime.TotalDays);
            var separator = options.AcceptUrl.Contains('?', StringComparison.Ordinal) ? '&' : '?';
            var values = new Dictionary<string, string>
            {
                [EmailValueKeys.Link] =
                    $"{options.AcceptUrl}{separator}{WorkspaceInvitationOptions.TokenQueryName}={token.Value}",
                [EmailValueKeys.Days] = days.ToString(CultureInfo.InvariantCulture),
                [EmailValueKeys.Workspace] = message.WorkspaceName,
                [EmailValueKeys.Inviter] = message.InviterName,
            };

            await emailSender.SendAsync(
                new EmailMessage(invitation.Email, EmailTemplate.WorkspaceInvitation, values, message.Locale),
                cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(
                exception,
                "The invitation email for invitation {InvitationId} could not be sent.",
                invitation.Id);
        }
    }

    private sealed class InvitationMessage
    {
        public string WorkspaceName { get; set; } = string.Empty;

        public string InviterName { get; set; } = string.Empty;

        public string? Locale { get; set; }
    }
}
