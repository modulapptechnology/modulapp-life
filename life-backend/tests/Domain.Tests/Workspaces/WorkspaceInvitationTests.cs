using Life.Domain.Workspaces;

namespace Life.Domain.Tests.Workspaces;

public class WorkspaceInvitationTests
{
    private static readonly DateTime _now = new(2026, 12, 4, 12, 0, 0, DateTimeKind.Utc);

    private static WorkspaceInvitation CreateInvitation(InvitationStatus status = InvitationStatus.Pending)
    {
        return new WorkspaceInvitation { Status = status, ExpiresAt = _now.AddDays(7) };
    }

    [Fact]
    public void CanBeAnswered_WhenPendingAndNotExpired_ReturnsTrue()
    {
        var invitation = CreateInvitation();

        var canBeAnswered = invitation.CanBeAnswered(_now);

        Assert.True(canBeAnswered);
    }

    [Fact]
    public void CanBeAnswered_WhenExpired_ReturnsFalse()
    {
        var invitation = CreateInvitation();

        var canBeAnswered = invitation.CanBeAnswered(_now.AddDays(7));

        Assert.False(canBeAnswered);
    }

    [Theory]
    [InlineData(InvitationStatus.Accepted)]
    [InlineData(InvitationStatus.Revoked)]
    [InlineData(InvitationStatus.Declined)]
    [InlineData(InvitationStatus.Expired)]
    public void CanBeAnswered_WhenAlreadyClosed_ReturnsFalse(InvitationStatus status)
    {
        var invitation = CreateInvitation(status);

        var canBeAnswered = invitation.CanBeAnswered(_now);

        Assert.False(canBeAnswered);
    }

    [Fact]
    public void StatusAt_WhenPendingPastItsExpiration_ReturnsExpired()
    {
        var invitation = CreateInvitation();

        var status = invitation.StatusAt(_now.AddDays(8));

        Assert.Equal(InvitationStatus.Expired, status);
    }

    [Fact]
    public void StatusAt_WhenAccepted_KeepsTheStatusEvenPastTheExpiration()
    {
        var invitation = CreateInvitation(InvitationStatus.Accepted);

        var status = invitation.StatusAt(_now.AddDays(8));

        Assert.Equal(InvitationStatus.Accepted, status);
    }

    [Fact]
    public void ExpireIfDue_WhenPastItsExpiration_StoresTheExpiredStatus()
    {
        var invitation = CreateInvitation();

        invitation.ExpireIfDue(_now.AddDays(8));

        Assert.Equal(InvitationStatus.Expired, invitation.Status);
    }

    [Fact]
    public void ExpireIfDue_WhenStillValid_KeepsItPending()
    {
        var invitation = CreateInvitation();

        invitation.ExpireIfDue(_now);

        Assert.Equal(InvitationStatus.Pending, invitation.Status);
    }

    [Fact]
    public void Accept_WhenAnswerable_StoresAcceptedAndBlocksAnotherAnswer()
    {
        var invitation = CreateInvitation();

        invitation.Accept(_now);

        Assert.Equal((InvitationStatus.Accepted, false), (invitation.Status, invitation.CanBeAnswered(_now)));
    }

    [Fact]
    public void Decline_WhenAnswerable_StoresDeclined()
    {
        var invitation = CreateInvitation();

        invitation.Decline(_now);

        Assert.Equal(InvitationStatus.Declined, invitation.Status);
    }

    [Fact]
    public void Revoke_WhenAnswerable_StoresRevoked()
    {
        var invitation = CreateInvitation();

        invitation.Revoke(_now);

        Assert.Equal(InvitationStatus.Revoked, invitation.Status);
    }

    [Fact]
    public void Accept_WhenExpired_ThrowsInvalidOperationException()
    {
        var invitation = CreateInvitation();

        var act = () => invitation.Accept(_now.AddDays(7));

        Assert.Throws<InvalidOperationException>(act);
    }

    [Fact]
    public void Accept_WhenAlreadyAccepted_ThrowsInvalidOperationException()
    {
        var invitation = CreateInvitation(InvitationStatus.Accepted);

        var act = () => invitation.Accept(_now);

        Assert.Throws<InvalidOperationException>(act);
    }
}
