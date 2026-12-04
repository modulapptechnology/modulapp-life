using Life.Application.Tests.Support;
using Life.Application.Workspaces;
using Life.Domain.Workspaces;
using NSubstitute;

namespace Life.Application.Tests.Workspaces;

public class ListWorkspaceInvitationsTests
{
    private static readonly DateTimeOffset _now = new(2026, 12, 4, 12, 0, 0, TimeSpan.Zero);

    private static readonly Guid _workspaceId = Guid.Parse("22222222-2222-2222-2222-222222222222");

    [Fact]
    public async Task ExecuteAsync_WithStoredInvitations_ReturnsThemWithTheirStatusAtThisMoment()
    {
        var invitations = Substitute.For<IWorkspaceInvitationRepository>();
        invitations.ListByWorkspaceAsync(_workspaceId, Arg.Any<CancellationToken>())
            .Returns(new List<WorkspaceInvitation>
            {
                new() { Status = InvitationStatus.Pending, ExpiresAt = _now.UtcDateTime.AddDays(1) },
                new() { Status = InvitationStatus.Pending, ExpiresAt = _now.UtcDateTime.AddDays(-1) },
                new() { Status = InvitationStatus.Accepted, ExpiresAt = _now.UtcDateTime.AddDays(-1) },
            });
        var sut = new ListWorkspaceInvitations(invitations, new FixedTimeProvider(_now));

        var result = await sut.ExecuteAsync(_workspaceId);

        Assert.Equal(
            [InvitationStatus.Pending, InvitationStatus.Expired, InvitationStatus.Accepted],
            result.Select(invitation => invitation.Status));
    }

    [Fact]
    public async Task ExecuteAsync_WithoutInvitations_ReturnsAnEmptyList()
    {
        var invitations = Substitute.For<IWorkspaceInvitationRepository>();
        invitations.ListByWorkspaceAsync(_workspaceId, Arg.Any<CancellationToken>())
            .Returns(new List<WorkspaceInvitation>());
        var sut = new ListWorkspaceInvitations(invitations, new FixedTimeProvider(_now));

        var result = await sut.ExecuteAsync(_workspaceId);

        Assert.Empty(result);
    }
}
