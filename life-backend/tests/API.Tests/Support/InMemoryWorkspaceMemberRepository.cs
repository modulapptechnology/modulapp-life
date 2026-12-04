using Life.Application.Workspaces;
using Life.Domain.Workspaces;

namespace Life.API.Tests.Support;

public sealed class InMemoryWorkspaceMemberRepository(InMemoryWorkspaceRepository workspaces)
    : IWorkspaceMemberRepository
{
    public void Add(WorkspaceMember member)
    {
        workspaces.Workspaces.Single(workspace => workspace.Id == member.WorkspaceId).Members.Add(member);
    }

    public Task<WorkspaceMember?> FindAsync(
        Guid workspaceId,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var member = workspaces.Workspaces
            .Where(workspace => workspace.Id == workspaceId)
            .SelectMany(workspace => workspace.Members)
            .FirstOrDefault(candidate => candidate.UserId == userId);

        return Task.FromResult(member);
    }

    public void Remove(WorkspaceMember member)
    {
        foreach (var workspace in workspaces.Workspaces)
        {
            workspace.Members.Remove(member);
        }
    }
}
