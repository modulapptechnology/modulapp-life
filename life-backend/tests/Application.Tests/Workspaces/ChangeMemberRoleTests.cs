using Life.Application.Audit;
using Life.Application.Common;
using Life.Application.Tests.Support;
using Life.Application.Workspaces;
using Life.Domain.Audit;
using Life.Domain.Workspaces;
using NSubstitute;

namespace Life.Application.Tests.Workspaces;

public class ChangeMemberRoleTests
{
    private static readonly Guid _workspaceId = Guid.Parse("22222222-2222-2222-2222-222222222222");

    private static readonly Guid _actorId = Guid.Parse("11111111-1111-1111-1111-111111111111");

    private static readonly Guid _targetId = Guid.Parse("33333333-3333-3333-3333-333333333333");

    private static readonly Guid _memberRowId = Guid.Parse("44444444-4444-4444-4444-444444444444");

    private readonly IWorkspaceMembershipReader _memberships = Substitute.For<IWorkspaceMembershipReader>();

    private readonly IWorkspaceMemberRepository _members = Substitute.For<IWorkspaceMemberRepository>();

    private readonly IAuditLog _audit = Substitute.For<IAuditLog>();

    private ChangeMemberRole CreateSut(
        WorkspaceRole? actorRole,
        WorkspaceMember? target,
        IUnitOfWork? unitOfWork = null)
    {
        _memberships.FindRoleAsync(_workspaceId, _actorId, Arg.Any<CancellationToken>()).Returns(actorRole);
        _members.FindAsync(_workspaceId, _targetId, Arg.Any<CancellationToken>()).Returns(target);

        return new ChangeMemberRole(_memberships, _members, unitOfWork ?? new PassThroughUnitOfWork(), _audit);
    }

    private static WorkspaceMember Target(WorkspaceRole role, Guid? userId = null)
    {
        return new WorkspaceMember { Id = _memberRowId, UserId = userId ?? _targetId, Role = role };
    }

    [Theory]
    [InlineData(WorkspaceRole.Owner, WorkspaceRole.Member, WorkspaceRole.Admin)]
    [InlineData(WorkspaceRole.Owner, WorkspaceRole.Admin, WorkspaceRole.Member)]
    [InlineData(WorkspaceRole.Admin, WorkspaceRole.Member, WorkspaceRole.Member)]
    public async Task ExecuteAsync_WithAllowedChange_UpdatesTheRole(
        WorkspaceRole actorRole,
        WorkspaceRole currentRole,
        WorkspaceRole newRole)
    {
        var target = Target(currentRole);
        var sut = CreateSut(actorRole, target);

        var outcome = await sut.ExecuteAsync(_actorId, _workspaceId, _targetId, new ChangeMemberRoleRequest(newRole));

        Assert.Equal((MemberChangeOutcome.Succeeded, newRole), (outcome, target.Role));
    }

    [Fact]
    public async Task ExecuteAsync_WithAllowedChange_RecordsTheChange()
    {
        var sut = CreateSut(WorkspaceRole.Owner, Target(WorkspaceRole.Member));

        await sut.ExecuteAsync(_actorId, _workspaceId, _targetId, new ChangeMemberRoleRequest(WorkspaceRole.Admin));

        _audit.Received(1).Record(new AuditEntry(
            AuditAction.MemberRoleChanged,
            AuditResourceType.WorkspaceMember,
            _memberRowId,
            _actorId,
            _workspaceId,
            AuditOutcome.Succeeded));
    }

    [Fact]
    public async Task ExecuteAsync_WithTheCurrentRole_SucceedsWithoutRecordingAnything()
    {
        var sut = CreateSut(WorkspaceRole.Owner, Target(WorkspaceRole.Admin));

        var outcome = await sut.ExecuteAsync(
            _actorId, _workspaceId, _targetId, new ChangeMemberRoleRequest(WorkspaceRole.Admin));

        Assert.Equal(MemberChangeOutcome.Succeeded, outcome);
        _audit.DidNotReceiveWithAnyArgs().Record(default!);
    }

    [Fact]
    public async Task ExecuteAsync_WhenTheTargetIsTheOwner_RejectsAndKeepsTheRole()
    {
        var target = Target(WorkspaceRole.Owner);
        var sut = CreateSut(WorkspaceRole.Admin, target);

        var outcome = await sut.ExecuteAsync(
            _actorId, _workspaceId, _targetId, new ChangeMemberRoleRequest(WorkspaceRole.Member));

        Assert.Equal((MemberChangeOutcome.OwnerProtected, WorkspaceRole.Owner), (outcome, target.Role));
    }

    [Fact]
    public async Task ExecuteAsync_WhenAnAdminRaisesSomeoneToAdmin_ReturnsInsufficientRole()
    {
        var target = Target(WorkspaceRole.Member);
        var sut = CreateSut(WorkspaceRole.Admin, target);

        var outcome = await sut.ExecuteAsync(
            _actorId, _workspaceId, _targetId, new ChangeMemberRoleRequest(WorkspaceRole.Admin));

        Assert.Equal((MemberChangeOutcome.InsufficientRole, WorkspaceRole.Member), (outcome, target.Role));
    }

    [Fact]
    public async Task ExecuteAsync_WhenAnAdminChangesAnotherAdmin_ReturnsInsufficientRole()
    {
        var target = Target(WorkspaceRole.Admin);
        var sut = CreateSut(WorkspaceRole.Admin, target);

        var outcome = await sut.ExecuteAsync(
            _actorId, _workspaceId, _targetId, new ChangeMemberRoleRequest(WorkspaceRole.Member));

        Assert.Equal((MemberChangeOutcome.InsufficientRole, WorkspaceRole.Admin), (outcome, target.Role));
    }

    [Fact]
    public async Task ExecuteAsync_WhenTheActorChangesThemselves_ReturnsSelfChange()
    {
        var target = Target(WorkspaceRole.Admin, userId: _actorId);
        _members.FindAsync(_workspaceId, _actorId, Arg.Any<CancellationToken>()).Returns(target);
        var sut = CreateSut(WorkspaceRole.Admin, target: null);

        var outcome = await sut.ExecuteAsync(
            _actorId, _workspaceId, _actorId, new ChangeMemberRoleRequest(WorkspaceRole.Member));

        Assert.Equal(MemberChangeOutcome.SelfChange, outcome);
    }

    [Fact]
    public async Task ExecuteAsync_WithAnUnknownTarget_ReturnsNotFound()
    {
        var sut = CreateSut(WorkspaceRole.Owner, target: null);

        var outcome = await sut.ExecuteAsync(
            _actorId, _workspaceId, _targetId, new ChangeMemberRoleRequest(WorkspaceRole.Admin));

        Assert.Equal(MemberChangeOutcome.NotFound, outcome);
    }

    [Fact]
    public async Task ExecuteAsync_WhenTheSaveDetectsAConcurrentChange_ReturnsVersionConflict()
    {
        var unitOfWork = Substitute.For<IUnitOfWork>();
        unitOfWork.ExecuteInTransactionAsync(
                Arg.Any<Func<CancellationToken, Task<MemberChangeOutcome>>>(),
                Arg.Any<CancellationToken>())
            .Returns<Task<MemberChangeOutcome>>(_ => throw new ConcurrencyConflictException(new Exception()));
        var sut = CreateSut(WorkspaceRole.Owner, Target(WorkspaceRole.Member), unitOfWork);

        var outcome = await sut.ExecuteAsync(
            _actorId, _workspaceId, _targetId, new ChangeMemberRoleRequest(WorkspaceRole.Admin));

        Assert.Equal(MemberChangeOutcome.VersionConflict, outcome);
    }
}
