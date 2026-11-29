using Life.Application.Workspaces;
using Life.Domain.Workspaces;
using NSubstitute;

namespace Life.Application.Tests.Workspaces;

public class GetWorkspaceTests
{
    private static readonly Guid _userId = Guid.Parse("11111111-1111-1111-1111-111111111111");

    private static readonly Guid _workspaceId = Guid.Parse("22222222-2222-2222-2222-222222222222");

    private readonly IWorkspaceRepository _workspaces = Substitute.For<IWorkspaceRepository>();

    [Fact]
    public async Task ExecuteAsync_WhenTheUserIsAMember_ReturnsTheWorkspace()
    {
        var stored = new WorkspaceSummaryResponse(
            _workspaceId,
            "Home",
            null,
            WorkspaceType.Personal,
            WorkspaceStatus.Active,
            WorkspaceRole.Member,
            "1");
        _workspaces.FindByMemberAsync(_workspaceId, _userId, Arg.Any<CancellationToken>()).Returns(stored);

        var result = await new GetWorkspace(_workspaces).ExecuteAsync(_userId, _workspaceId);

        Assert.Same(stored, result);
    }

    [Fact]
    public async Task ExecuteAsync_WhenTheUserIsNotAMember_ReturnsNull()
    {
        _workspaces.FindByMemberAsync(_workspaceId, _userId, Arg.Any<CancellationToken>())
            .Returns((WorkspaceSummaryResponse?)null);

        var result = await new GetWorkspace(_workspaces).ExecuteAsync(_userId, _workspaceId);

        Assert.Null(result);
    }

    [Fact]
    public async Task ExecuteAsync_WithACancellationToken_PassesItToTheRepository()
    {
        using var source = new CancellationTokenSource();

        await new GetWorkspace(_workspaces).ExecuteAsync(_userId, _workspaceId, source.Token);

        await _workspaces.Received(1).FindByMemberAsync(_workspaceId, _userId, source.Token);
    }
}
