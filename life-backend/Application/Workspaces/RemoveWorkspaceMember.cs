using Life.Application.Audit;
using Life.Application.Common;
using Life.Domain.Audit;

namespace Life.Application.Workspaces;

public sealed class RemoveWorkspaceMember(
    IWorkspaceMembershipReader memberships,
    IWorkspaceMemberRepository members,
    IUnitOfWork unitOfWork,
    IAuditLog audit)
{
    public async Task<MemberChangeOutcome> ExecuteAsync(
        Guid actorId,
        Guid workspaceId,
        Guid targetUserId,
        CancellationToken cancellationToken = default)
    {
        try
        {
            return await unitOfWork.ExecuteInTransactionAsync(
                async token =>
                {
                    var actorRole = await memberships.FindRoleAsync(workspaceId, actorId, token);
                    var target = await members.FindAsync(workspaceId, targetUserId, token);

                    if (actorRole is null || target is null)
                    {
                        return MemberChangeOutcome.NotFound;
                    }

                    var rejection = MemberChangeRules.Check(actorId, actorRole.Value, target, newRole: null);

                    if (rejection is not null)
                    {
                        return rejection.Value;
                    }

                    members.Remove(target);
                    audit.Record(new AuditEntry(
                        AuditAction.MemberRemoved,
                        AuditResourceType.WorkspaceMember,
                        target.Id,
                        actorId,
                        workspaceId,
                        AuditOutcome.Succeeded));

                    return MemberChangeOutcome.Succeeded;
                },
                cancellationToken);
        }
        catch (ConcurrencyConflictException)
        {
            return MemberChangeOutcome.VersionConflict;
        }
    }
}
