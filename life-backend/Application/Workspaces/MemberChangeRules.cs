using Life.Domain.Workspaces;

namespace Life.Application.Workspaces;

internal static class MemberChangeRules
{
    public static MemberChangeOutcome? Check(
        Guid actorId,
        WorkspaceRole actorRole,
        WorkspaceMember target,
        WorkspaceRole? newRole)
    {
        if (target.Role == WorkspaceRole.Owner)
        {
            return MemberChangeOutcome.OwnerProtected;
        }

        if (target.UserId == actorId)
        {
            return MemberChangeOutcome.SelfChange;
        }

        if (target.Role >= actorRole || newRole >= actorRole)
        {
            return MemberChangeOutcome.InsufficientRole;
        }

        return null;
    }
}
