using Life.Domain.Workspaces;

namespace Life.Application.Workspaces;

public interface IWorkspaceMemberRepository
{
    Task<WorkspaceMember?> FindAsync(
        Guid workspaceId,
        Guid userId,
        CancellationToken cancellationToken = default);

    void Add(WorkspaceMember member);

    void Remove(WorkspaceMember member);
}
