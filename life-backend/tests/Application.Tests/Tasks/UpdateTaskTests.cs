using Life.Application.Common;
using Life.Application.Tasks;
using Life.Application.Tests.Support;
using Life.Application.Workspaces;
using Life.Domain.Tasks;
using Life.Domain.Workspaces;
using NSubstitute;

namespace Life.Application.Tests.Tasks;

public class UpdateTaskTests
{
    private const uint _version = 41;

    private static readonly Guid _userId = Guid.Parse("11111111-1111-1111-1111-111111111111");

    private static readonly Guid _workspaceId = Guid.Parse("22222222-2222-2222-2222-222222222222");

    private static readonly Guid _taskId = Guid.Parse("33333333-3333-3333-3333-333333333333");

    private readonly IWorkspaceRepository _workspaces = Substitute.For<IWorkspaceRepository>();

    private readonly ITaskRepository _tasks = Substitute.For<ITaskRepository>();

    private readonly TaskItem _task = new()
    {
        Id = _taskId,
        Title = "Old",
        Description = "Old description",
        Priority = TaskItemPriority.Low,
        WorkspaceId = _workspaceId,
        RowVersion = _version,
    };

    private UpdateTask CreateSut(
        WorkspaceStatus? workspaceStatus = WorkspaceStatus.Active,
        bool taskExists = true,
        IUnitOfWork? unitOfWork = null)
    {
        Workspace? workspace = workspaceStatus is null
            ? null
            : new Workspace { Id = _workspaceId, Status = workspaceStatus.Value };
        _workspaces.FindAsync(_workspaceId, Arg.Any<CancellationToken>()).Returns(workspace);
        _tasks.FindAsync(_workspaceId, _taskId, Arg.Any<CancellationToken>()).Returns(taskExists ? _task : null);
        _tasks.GetAsync(_workspaceId, _taskId, Arg.Any<CancellationToken>()).Returns(NewResponse());

        return new UpdateTask(_workspaces, _tasks, unitOfWork ?? new PassThroughUnitOfWork());
    }

    private static TaskResponse NewResponse()
    {
        return new TaskResponse(
            _taskId, "New", null, TaskItemStatus.Todo, TaskItemPriority.High, null, null,
            _userId, null, null, DateTime.UtcNow, DateTime.UtcNow, RowVersionToken.Format(_version + 1));
    }

    private static UpdateTaskRequest Request(
        string title = "  New  ",
        string? description = "  New description  ",
        TaskItemPriority priority = TaskItemPriority.High,
        DateTime? plannedAt = null,
        DateTime? dueAt = null,
        uint version = _version)
    {
        return new UpdateTaskRequest(title, description, priority, plannedAt, dueAt, RowVersionToken.Format(version));
    }

    [Fact]
    public async Task ExecuteAsync_WithTheCurrentVersion_UpdatesTheTaskAndRecordsWhoEditedIt()
    {
        var sut = CreateSut();

        await sut.ExecuteAsync(_userId, _workspaceId, _taskId, Request());

        Assert.Equal(
            ("New", "New description", TaskItemPriority.High, _userId),
            (_task.Title, _task.Description, _task.Priority, _task.UpdatedById));
    }

    [Fact]
    public async Task ExecuteAsync_WithTheCurrentVersion_ReturnsTheUpdatedTask()
    {
        var sut = CreateSut();

        var result = await sut.ExecuteAsync(_userId, _workspaceId, _taskId, Request());

        Assert.Equal((TaskChangeOutcome.Succeeded, "New"), (result.Outcome, result.Task?.Title));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    public async Task ExecuteAsync_WithBlankDescription_ClearsTheDescription(string? description)
    {
        var sut = CreateSut();

        await sut.ExecuteAsync(_userId, _workspaceId, _taskId, Request(description: description));

        Assert.Null(_task.Description);
    }

    [Fact]
    public async Task ExecuteAsync_WithDatesOfDifferentKinds_StoresThemAsUtc()
    {
        var sut = CreateSut();
        var planned = new DateTime(2026, 12, 1, 8, 0, 0, DateTimeKind.Unspecified);
        var due = new DateTime(2026, 12, 2, 8, 0, 0, DateTimeKind.Local);

        await sut.ExecuteAsync(_userId, _workspaceId, _taskId, Request(plannedAt: planned, dueAt: due));

        Assert.Equal(
            (DateTimeKind.Utc, planned, DateTimeKind.Utc, due.ToUniversalTime()),
            (_task.PlannedAt?.Kind, _task.PlannedAt, _task.DueAt?.Kind, _task.DueAt));
    }

    [Fact]
    public async Task ExecuteAsync_WithAStaleVersion_ReturnsVersionConflictAndKeepsTheData()
    {
        var sut = CreateSut();

        var result = await sut.ExecuteAsync(_userId, _workspaceId, _taskId, Request(version: _version - 1));

        Assert.Equal(
            (TaskChangeOutcome.VersionConflict, "Old", (Guid?)null),
            (result.Outcome, _task.Title, _task.UpdatedById));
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

        var result = await sut.ExecuteAsync(_userId, _workspaceId, _taskId, Request());

        Assert.Equal(TaskChangeOutcome.VersionConflict, result.Outcome);
    }

    [Fact]
    public async Task ExecuteAsync_WhenTheTaskIsNotInTheWorkspace_ReturnsNotFound()
    {
        var sut = CreateSut(taskExists: false);

        var result = await sut.ExecuteAsync(_userId, _workspaceId, _taskId, Request());

        Assert.Equal((TaskChangeOutcome.NotFound, "Old"), (result.Outcome, _task.Title));
    }

    [Fact]
    public async Task ExecuteAsync_WhenTheWorkspaceIsArchived_ReturnsArchivedAndKeepsTheData()
    {
        var sut = CreateSut(WorkspaceStatus.Archived);

        var result = await sut.ExecuteAsync(_userId, _workspaceId, _taskId, Request());

        Assert.Equal((TaskChangeOutcome.WorkspaceArchived, "Old"), (result.Outcome, _task.Title));
    }

    [Fact]
    public async Task ExecuteAsync_WhenTheWorkspaceDoesNotExist_ReturnsNotFound()
    {
        var sut = CreateSut(workspaceStatus: null);

        var result = await sut.ExecuteAsync(_userId, _workspaceId, _taskId, Request());

        Assert.Equal(TaskChangeOutcome.NotFound, result.Outcome);
    }
}
