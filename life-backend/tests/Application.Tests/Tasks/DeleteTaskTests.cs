using Life.Application.Audit;
using Life.Application.Common;
using Life.Application.Tasks;
using Life.Application.Tests.Support;
using Life.Application.Workspaces;
using Life.Domain.Audit;
using Life.Domain.Tasks;
using Life.Domain.Workspaces;
using NSubstitute;

namespace Life.Application.Tests.Tasks;

public class DeleteTaskTests
{
    private static readonly Guid _userId = Guid.Parse("11111111-1111-1111-1111-111111111111");

    private static readonly Guid _workspaceId = Guid.Parse("22222222-2222-2222-2222-222222222222");

    private static readonly Guid _taskId = Guid.Parse("33333333-3333-3333-3333-333333333333");

    private readonly IWorkspaceRepository _workspaces = Substitute.For<IWorkspaceRepository>();

    private readonly ITaskRepository _tasks = Substitute.For<ITaskRepository>();

    private readonly IAuditLog _audit = Substitute.For<IAuditLog>();

    private readonly TaskItem _task = new() { Id = _taskId, WorkspaceId = _workspaceId };

    private DeleteTask CreateSut(
        WorkspaceStatus? workspaceStatus = WorkspaceStatus.Active,
        bool taskExists = true,
        bool hasSubtasks = false,
        IUnitOfWork? unitOfWork = null)
    {
        Workspace? workspace = workspaceStatus is null
            ? null
            : new Workspace { Id = _workspaceId, Status = workspaceStatus.Value };
        _workspaces.FindAsync(_workspaceId, Arg.Any<CancellationToken>()).Returns(workspace);
        _tasks.FindAsync(_workspaceId, _taskId, Arg.Any<CancellationToken>()).Returns(taskExists ? _task : null);
        _tasks.HasSubtasksAsync(_taskId, Arg.Any<CancellationToken>()).Returns(hasSubtasks);

        return new DeleteTask(_workspaces, _tasks, unitOfWork ?? new PassThroughUnitOfWork(), _audit);
    }

    [Fact]
    public async Task ExecuteAsync_WithAnExistingTask_RemovesItAndRecordsWhoDeletedIt()
    {
        var sut = CreateSut();

        var outcome = await sut.ExecuteAsync(_userId, _workspaceId, _taskId);

        Assert.Equal((TaskChangeOutcome.Succeeded, _userId), (outcome, _task.DeletedById));
        _tasks.Received(1).Remove(_task);
    }

    [Fact]
    public async Task ExecuteAsync_WhenTheTaskIsNotInTheWorkspace_ReturnsNotFoundAndRemovesNothing()
    {
        var sut = CreateSut(taskExists: false);

        var outcome = await sut.ExecuteAsync(_userId, _workspaceId, _taskId);

        Assert.Equal(TaskChangeOutcome.NotFound, outcome);
        _tasks.DidNotReceive().Remove(Arg.Any<TaskItem>());
    }

    [Fact]
    public async Task ExecuteAsync_WhenTheWorkspaceIsArchived_ReturnsArchivedAndRemovesNothing()
    {
        var sut = CreateSut(WorkspaceStatus.Archived);

        var outcome = await sut.ExecuteAsync(_userId, _workspaceId, _taskId);

        Assert.Equal(TaskChangeOutcome.WorkspaceArchived, outcome);
        _tasks.DidNotReceive().Remove(Arg.Any<TaskItem>());
    }

    [Fact]
    public async Task ExecuteAsync_WhenTheWorkspaceDoesNotExist_ReturnsNotFoundAndRemovesNothing()
    {
        var sut = CreateSut(workspaceStatus: null);

        var outcome = await sut.ExecuteAsync(_userId, _workspaceId, _taskId);

        Assert.Equal(TaskChangeOutcome.NotFound, outcome);
        _tasks.DidNotReceive().Remove(Arg.Any<TaskItem>());
    }

    [Fact]
    public async Task ExecuteAsync_WhenTheTaskHasSubtasks_ReturnsHasSubtasksAndRemovesNothing()
    {
        var sut = CreateSut(hasSubtasks: true);

        var outcome = await sut.ExecuteAsync(_userId, _workspaceId, _taskId);

        Assert.Equal(TaskChangeOutcome.HasSubtasks, outcome);
        _tasks.DidNotReceive().Remove(Arg.Any<TaskItem>());
    }

    [Fact]
    public async Task ExecuteAsync_WhenTheDatabaseDetectsAConcurrentChange_ReturnsVersionConflict()
    {
        var unitOfWork = Substitute.For<IUnitOfWork>();
        unitOfWork.ExecuteInTransactionAsync(
                Arg.Any<Func<CancellationToken, Task<TaskChangeOutcome>>>(),
                Arg.Any<CancellationToken>())
            .Returns<TaskChangeOutcome>(_ => throw new ConcurrencyConflictException(new InvalidOperationException()));
        var sut = CreateSut(unitOfWork: unitOfWork);

        var outcome = await sut.ExecuteAsync(_userId, _workspaceId, _taskId);

        Assert.Equal(TaskChangeOutcome.VersionConflict, outcome);
    }

    [Fact]
    public async Task ExecuteAsync_WithAnExistingTask_RecordsTheDeletion()
    {
        var sut = CreateSut();

        await sut.ExecuteAsync(_userId, _workspaceId, _taskId);

        _audit.Received(1).Record(new AuditEntry(
            AuditAction.TaskDeleted,
            AuditResourceType.Task,
            _taskId,
            _userId,
            _workspaceId,
            AuditOutcome.Succeeded));
    }

    [Fact]
    public async Task ExecuteAsync_WithAnUnknownTask_DoesNotRecordAnything()
    {
        var sut = CreateSut(taskExists: false);

        await sut.ExecuteAsync(_userId, _workspaceId, _taskId);

        _audit.DidNotReceiveWithAnyArgs().Record(default!);
    }
}
