using Life.Application.Audit;
using Life.Application.Common;
using Life.Domain.Audit;

namespace Life.Application.Workspaces;

public sealed class ChangeMemberRole(
    IWorkspaceMembershipReader memberships,
    IWorkspaceMemberRepository members,
    IUnitOfWork unitOfWork,
    IAuditLog audit)
{
    public async Task<MemberChangeOutcome> ExecuteAsync(
        Guid actorId,
        Guid workspaceId,
        Guid targetUserId,
        ChangeMemberRoleRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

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

                    var rejection = MemberChangeRules.Check(actorId, actorRole.Value, target, request.Role);

                    if (rejection is not null)
                    {
                        return rejection.Value;
                    }

                    if (target.Role != request.Role)
                    {
                        target.Role = request.Role;
                        audit.Record(new AuditEntry(
                            AuditAction.MemberRoleChanged,
                            AuditResourceType.WorkspaceMember,
                            target.Id,
                            actorId,
                            workspaceId,
                            AuditOutcome.Succeeded));
                    }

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
