using Life.Application.Audit;
using Life.Application.Tests.Support;
using Life.Application.Workspaces;
using Life.Domain.Audit;
using Life.Domain.Workspaces;
using NSubstitute;

namespace Life.Application.Tests.Workspaces;

public class RemoveWorkspaceMemberTests
{
    private static readonly Guid _workspaceId = Guid.Parse("22222222-2222-2222-2222-222222222222");

    private static readonly Guid _actorId = Guid.Parse("11111111-1111-1111-1111-111111111111");

    private static readonly Guid _targetId = Guid.Parse("33333333-3333-3333-3333-333333333333");

    private static readonly Guid _memberRowId = Guid.Parse("44444444-4444-4444-4444-444444444444");

    private readonly IWorkspaceMembershipReader _memberships = Substitute.For<IWorkspaceMembershipReader>();

    private readonly IWorkspaceMemberRepository _members = Substitute.For<IWorkspaceMemberRepository>();

    private readonly IAuditLog _audit = Substitute.For<IAuditLog>();

    private RemoveWorkspaceMember CreateSut(WorkspaceRole? actorRole, WorkspaceMember? target)
    {
        _memberships.FindRoleAsync(_workspaceId, _actorId, Arg.Any<CancellationToken>()).Returns(actorRole);
        _members.FindAsync(_workspaceId, _targetId, Arg.Any<CancellationToken>()).Returns(target);

        return new RemoveWorkspaceMember(_memberships, _members, new PassThroughUnitOfWork(), _audit);
    }

    private static WorkspaceMember Target(WorkspaceRole role)
    {
        return new WorkspaceMember { Id = _memberRowId, UserId = _targetId, Role = role };
    }

    [Theory]
    [InlineData(WorkspaceRole.Owner, WorkspaceRole.Admin)]
    [InlineData(WorkspaceRole.Owner, WorkspaceRole.Member)]
    [InlineData(WorkspaceRole.Admin, WorkspaceRole.Member)]
    public async Task ExecuteAsync_WithAllowedRemoval_RemovesTheMember(WorkspaceRole actorRole, WorkspaceRole targetRole)
    {
        var target = Target(targetRole);
        var sut = CreateSut(actorRole, target);

        var outcome = await sut.ExecuteAsync(_actorId, _workspaceId, _targetId);

        Assert.Equal(MemberChangeOutcome.Succeeded, outcome);
        _members.Received(1).Remove(target);
    }

    [Fact]
    public async Task ExecuteAsync_WithAllowedRemoval_RecordsTheRemoval()
    {
        var sut = CreateSut(WorkspaceRole.Owner, Target(WorkspaceRole.Member));

        await sut.ExecuteAsync(_actorId, _workspaceId, _targetId);

        _audit.Received(1).Record(new AuditEntry(
            AuditAction.MemberRemoved,
            AuditResourceType.WorkspaceMember,
            _memberRowId,
            _actorId,
            _workspaceId,
            AuditOutcome.Succeeded));
    }

    [Theory]
    [InlineData(WorkspaceRole.Owner)]
    [InlineData(WorkspaceRole.Admin)]
    public async Task ExecuteAsync_WhenTheTargetIsTheOwner_RejectsWithoutRemoving(WorkspaceRole actorRole)
    {
        var sut = CreateSut(actorRole, Target(WorkspaceRole.Owner));

        var outcome = await sut.ExecuteAsync(_actorId, _workspaceId, _targetId);

        Assert.Equal(MemberChangeOutcome.OwnerProtected, outcome);
        _members.DidNotReceiveWithAnyArgs().Remove(default!);
    }

    [Fact]
    public async Task ExecuteAsync_WhenAnAdminRemovesAnotherAdmin_ReturnsInsufficientRole()
    {
        var sut = CreateSut(WorkspaceRole.Admin, Target(WorkspaceRole.Admin));

        var outcome = await sut.ExecuteAsync(_actorId, _workspaceId, _targetId);

        Assert.Equal(MemberChangeOutcome.InsufficientRole, outcome);
        _audit.DidNotReceiveWithAnyArgs().Record(default!);
    }

    [Fact]
    public async Task ExecuteAsync_WhenTheActorRemovesThemselves_ReturnsSelfChange()
    {
        var self = new WorkspaceMember { Id = _memberRowId, UserId = _actorId, Role = WorkspaceRole.Admin };
        _members.FindAsync(_workspaceId, _actorId, Arg.Any<CancellationToken>()).Returns(self);
        var sut = CreateSut(WorkspaceRole.Admin, target: null);

        var outcome = await sut.ExecuteAsync(_actorId, _workspaceId, _actorId);

        Assert.Equal(MemberChangeOutcome.SelfChange, outcome);
    }

    [Fact]
    public async Task ExecuteAsync_WithAnUnknownTarget_ReturnsNotFound()
    {
        var sut = CreateSut(WorkspaceRole.Owner, target: null);

        var outcome = await sut.ExecuteAsync(_actorId, _workspaceId, _targetId);

        Assert.Equal(MemberChangeOutcome.NotFound, outcome);
    }
}
