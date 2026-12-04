namespace Life.Application.Workspaces;

public sealed class ListWorkspaceMembers(IWorkspaceMembershipReader memberships)
{
    public Task<IReadOnlyList<WorkspaceMemberSummary>> ExecuteAsync(
        Guid workspaceId,
        CancellationToken cancellationToken = default)
    {
        return memberships.ListMembersAsync(workspaceId, cancellationToken);
    }
}
