namespace Life.Application.Workspaces;

public sealed class ListWorkspaceInvitations(
    IWorkspaceInvitationRepository invitations,
    TimeProvider timeProvider)
{
    public async Task<IReadOnlyList<WorkspaceInvitationSummary>> ExecuteAsync(
        Guid workspaceId,
        CancellationToken cancellationToken = default)
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;
        var found = await invitations.ListByWorkspaceAsync(workspaceId, cancellationToken);

        return [.. found.Select(invitation => WorkspaceInvitationSummary.From(invitation, now))];
    }
}
