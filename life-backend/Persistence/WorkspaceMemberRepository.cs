using Life.Application.Workspaces;
using Life.Domain.Workspaces;
using Microsoft.EntityFrameworkCore;

namespace Life.Persistence;

public sealed class WorkspaceMemberRepository(LifeDbContext context) : IWorkspaceMemberRepository
{
    public Task<WorkspaceMember?> FindAsync(
        Guid workspaceId,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        return context.WorkspaceMembers.SingleOrDefaultAsync(
            member => member.WorkspaceId == workspaceId && member.UserId == userId,
            cancellationToken);
    }

    public void Add(WorkspaceMember member)
    {
        ArgumentNullException.ThrowIfNull(member);

        context.WorkspaceMembers.Add(member);
    }

    public void Remove(WorkspaceMember member)
    {
        ArgumentNullException.ThrowIfNull(member);

        context.WorkspaceMembers.Remove(member);
    }
}
