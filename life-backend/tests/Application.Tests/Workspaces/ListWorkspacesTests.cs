using Life.Application.Workspaces;
using Life.Domain.Workspaces;
using NSubstitute;

namespace Life.Application.Tests.Workspaces;

public class ListWorkspacesTests
{
    private static readonly Guid _userId = Guid.Parse("11111111-1111-1111-1111-111111111111");

    private readonly IWorkspaceRepository _workspaces = Substitute.For<IWorkspaceRepository>();

    [Fact]
    public async Task ExecuteAsync_WhenTheUserHasWorkspaces_ReturnsThem()
    {
        IReadOnlyList<WorkspaceSummaryResponse> stored =
        [
            new(
                Guid.NewGuid(),
                "Home",
                null,
                WorkspaceType.Personal,
                WorkspaceStatus.Active,
                WorkspaceRole.Member,
                "1"),
        ];
        _workspaces.ListByMemberAsync(_userId, Arg.Any<CancellationToken>()).Returns(stored);

        var result = await new ListWorkspaces(_workspaces).ExecuteAsync(_userId);

        Assert.Same(stored, result);
    }

    [Fact]
    public async Task ExecuteAsync_WhenTheUserHasNoWorkspaces_ReturnsAnEmptyList()
    {
        _workspaces.ListByMemberAsync(_userId, Arg.Any<CancellationToken>()).Returns([]);

        var result = await new ListWorkspaces(_workspaces).ExecuteAsync(_userId);

        Assert.Empty(result);
    }

    [Fact]
    public async Task ExecuteAsync_WithACancellationToken_PassesItToTheRepository()
    {
        using var source = new CancellationTokenSource();

        await new ListWorkspaces(_workspaces).ExecuteAsync(_userId, source.Token);

        await _workspaces.Received(1).ListByMemberAsync(_userId, source.Token);
    }
}
