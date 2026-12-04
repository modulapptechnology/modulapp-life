using Life.Domain.Common;

namespace Life.Domain.Workspaces;

public class WorkspaceInvitation : BaseEntity
{
    public Guid WorkspaceId { get; set; }

    public Workspace? Workspace { get; set; }

    public string Email { get; set; } = string.Empty;

    public WorkspaceRole Role { get; set; } = WorkspaceRole.Member;

    public string TokenHash { get; set; } = string.Empty;

    public InvitationStatus Status { get; set; } = InvitationStatus.Pending;

    public DateTime ExpiresAt { get; set; }

    public bool CanBeAnswered(DateTime now) => Status == InvitationStatus.Pending && now < ExpiresAt;

    public InvitationStatus StatusAt(DateTime now)
    {
        return Status == InvitationStatus.Pending && now >= ExpiresAt ? InvitationStatus.Expired : Status;
    }

    public void Accept(DateTime now) => Close(now, InvitationStatus.Accepted);

    public void Decline(DateTime now) => Close(now, InvitationStatus.Declined);

    public void Revoke(DateTime now) => Close(now, InvitationStatus.Revoked);

    public void ExpireIfDue(DateTime now)
    {
        Status = StatusAt(now);
    }

    private void Close(DateTime now, InvitationStatus status)
    {
        if (!CanBeAnswered(now))
        {
            throw new InvalidOperationException("The invitation is expired or already closed.");
        }

        Status = status;
    }
}
