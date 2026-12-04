using Life.Application.Workspaces;
using Life.Domain.Workspaces;
using NSubstitute;

namespace Life.Application.Tests.Workspaces;

public class ListWorkspaceMembersTests
{
    private static readonly Guid _workspaceId = Guid.Parse("22222222-2222-2222-2222-222222222222");

    [Fact]
    public async Task ExecuteAsync_Always_ReturnsTheMembersWithTheirRole()
    {
        var expected = new List<WorkspaceMemberSummary>
        {
            new(Guid.NewGuid(), "Ana", null, WorkspaceRole.Owner),
            new(Guid.NewGuid(), "Luis", null, WorkspaceRole.Member),
        };
        var memberships = Substitute.For<IWorkspaceMembershipReader>();
        memberships.ListMembersAsync(_workspaceId, Arg.Any<CancellationToken>()).Returns(expected);
        var sut = new ListWorkspaceMembers(memberships);

        var members = await sut.ExecuteAsync(_workspaceId);

        Assert.Equal(expected, members);
    }
}
