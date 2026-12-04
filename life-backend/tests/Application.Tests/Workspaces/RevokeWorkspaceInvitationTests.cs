using Life.Application.Tests.Support;
using Life.Application.Workspaces;
using Life.Domain.Workspaces;
using NSubstitute;

namespace Life.Application.Tests.Workspaces;

public class RevokeWorkspaceInvitationTests
{
    private static readonly DateTimeOffset _now = new(2026, 12, 4, 12, 0, 0, TimeSpan.Zero);

    private static readonly Guid _workspaceId = Guid.Parse("22222222-2222-2222-2222-222222222222");

    private static readonly Guid _actorId = Guid.Parse("11111111-1111-1111-1111-111111111111");

    private static readonly Guid _invitationId = Guid.Parse("44444444-4444-4444-4444-444444444444");

    private readonly IWorkspaceMembershipReader _memberships = Substitute.For<IWorkspaceMembershipReader>();

    private readonly IWorkspaceInvitationRepository _invitations = Substitute.For<IWorkspaceInvitationRepository>();

    private RevokeWorkspaceInvitation CreateSut(WorkspaceRole? actorRole, WorkspaceInvitation? invitation)
    {
        _memberships.FindRoleAsync(_workspaceId, _actorId, Arg.Any<CancellationToken>()).Returns(actorRole);
        _invitations.FindAsync(_workspaceId, _invitationId, Arg.Any<CancellationToken>()).Returns(invitation);

        return new RevokeWorkspaceInvitation(
            _memberships,
            _invitations,
            new PassThroughUnitOfWork(),
            new FixedTimeProvider(_now));
    }

    private static WorkspaceInvitation Invitation(
        WorkspaceRole role = WorkspaceRole.Member,
        InvitationStatus status = InvitationStatus.Pending,
        int expiresInDays = 3)
    {
        return new WorkspaceInvitation
        {
            Role = role,
            Status = status,
            ExpiresAt = _now.UtcDateTime.AddDays(expiresInDays),
        };
    }

    [Fact]
    public async Task ExecuteAsync_WithAPendingInvitation_MarksItRevoked()
    {
        var invitation = Invitation();
        var sut = CreateSut(WorkspaceRole.Admin, invitation);

        var outcome = await sut.ExecuteAsync(_actorId, _workspaceId, _invitationId);

        Assert.Equal((InvitationOutcome.Succeeded, InvitationStatus.Revoked), (outcome, invitation.Status));
    }

    [Fact]
    public async Task ExecuteAsync_WhenTheInvitationDoesNotExist_ReturnsNotFound()
    {
        var sut = CreateSut(WorkspaceRole.Admin, invitation: null);

        var outcome = await sut.ExecuteAsync(_actorId, _workspaceId, _invitationId);

        Assert.Equal(InvitationOutcome.NotFound, outcome);
    }

    [Fact]
    public async Task ExecuteAsync_WhenTheActorIsNotAMember_ReturnsNotFound()
    {
        var sut = CreateSut(actorRole: null, Invitation());

        var outcome = await sut.ExecuteAsync(_actorId, _workspaceId, _invitationId);

        Assert.Equal(InvitationOutcome.NotFound, outcome);
    }

    [Fact]
    public async Task ExecuteAsync_WhenTheInvitationRoleIsAboveTheOneOfTheActor_RejectsAndKeepsItPending()
    {
        var invitation = Invitation(WorkspaceRole.Admin);
        var sut = CreateSut(WorkspaceRole.Member, invitation);

        var outcome = await sut.ExecuteAsync(_actorId, _workspaceId, _invitationId);

        Assert.Equal(
            (InvitationOutcome.InsufficientRole, InvitationStatus.Pending),
            (outcome, invitation.Status));
    }

    [Theory]
    [InlineData(InvitationStatus.Accepted)]
    [InlineData(InvitationStatus.Revoked)]
    [InlineData(InvitationStatus.Declined)]
    public async Task ExecuteAsync_WhenTheInvitationIsAlreadyClosed_ReturnsUnavailableAndKeepsTheStatus(
        InvitationStatus status)
    {
        var invitation = Invitation(status: status);
        var sut = CreateSut(WorkspaceRole.Admin, invitation);

        var outcome = await sut.ExecuteAsync(_actorId, _workspaceId, _invitationId);

        Assert.Equal((InvitationOutcome.InvitationUnavailable, status), (outcome, invitation.Status));
    }

    [Fact]
    public async Task ExecuteAsync_WhenTheInvitationAlreadyExpired_ReturnsUnavailableAndStoresExpired()
    {
        var invitation = Invitation(expiresInDays: -1);
        var sut = CreateSut(WorkspaceRole.Admin, invitation);

        var outcome = await sut.ExecuteAsync(_actorId, _workspaceId, _invitationId);

        Assert.Equal(
            (InvitationOutcome.InvitationUnavailable, InvitationStatus.Expired),
            (outcome, invitation.Status));
    }
}
