using Life.Application.Common;
using Life.Application.Tasks;
using Life.Application.Tests.Support;
using Life.Application.Workspaces;
using Life.Domain.Tasks;
using Life.Domain.Workspaces;
using NSubstitute;

namespace Life.Application.Tests.Tasks;

public class CreateTaskTests
{
    private static readonly Guid _authorId = Guid.Parse("11111111-1111-1111-1111-111111111111");

    private static readonly Guid _workspaceId = Guid.Parse("22222222-2222-2222-2222-222222222222");

    private readonly IWorkspaceRepository _workspaces = Substitute.For<IWorkspaceRepository>();

    private readonly ITaskRepository _tasks = Substitute.For<ITaskRepository>();

    private CreateTask CreateSut(WorkspaceStatus? status = WorkspaceStatus.Active, IUnitOfWork? unitOfWork = null)
    {
        Workspace? workspace = status is null ? null : new Workspace { Id = _workspaceId, Status = status.Value };
        _workspaces.FindAsync(_workspaceId, Arg.Any<CancellationToken>()).Returns(workspace);

        return new CreateTask(_workspaces, _tasks, unitOfWork ?? new PassThroughUnitOfWork());
    }

    private TaskItem CaptureStoredTask()
    {
        return (TaskItem)_tasks.ReceivedCalls()
            .Single(call => call.GetMethodInfo().Name == nameof(ITaskRepository.Add))
            .GetArguments()[0]!;
    }

    private static CreateTaskRequest Request(
        string title = "Buy milk",
        string? description = null,
        TaskItemPriority? priority = null,
        DateTime? plannedAt = null,
        DateTime? dueAt = null)
    {
        return new CreateTaskRequest(title, description, priority, plannedAt, dueAt);
    }

    [Fact]
    public async Task ExecuteAsync_WithValidRequest_StoresTheTaskInTheWorkspaceWithTheAuthor()
    {
        var sut = CreateSut();

        await sut.ExecuteAsync(
            _authorId,
            _workspaceId,
            Request("  Buy milk  ", "  Two liters  ", TaskItemPriority.High));

        var stored = CaptureStoredTask();
        Assert.Equal(
            ("Buy milk", "Two liters", TaskItemPriority.High, _workspaceId, _authorId),
            (stored.Title, stored.Description, stored.Priority, stored.WorkspaceId, stored.AuthorId));
    }

    [Fact]
    public async Task ExecuteAsync_WithoutStatusOrPriority_StoresTheTaskAsTodoWithMediumPriority()
    {
        var sut = CreateSut();

        await sut.ExecuteAsync(_authorId, _workspaceId, Request());

        var stored = CaptureStoredTask();
        Assert.Equal((TaskItemStatus.Todo, TaskItemPriority.Medium), (stored.Status, stored.Priority));
    }

    [Fact]
    public async Task ExecuteAsync_WithValidRequest_ReturnsCreatedWithTheIdOfTheStoredTask()
    {
        var generatedId = Guid.NewGuid();
        _tasks.When(repository => repository.Add(Arg.Any<TaskItem>()))
            .Do(call => call.Arg<TaskItem>().Id = generatedId);
        var sut = CreateSut();

        var result = await sut.ExecuteAsync(_authorId, _workspaceId, Request());

        Assert.Equal((CreateTaskOutcome.Created, generatedId), (result.Outcome, result.Task?.Id));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task ExecuteAsync_WithBlankDescription_StoresNoDescription(string? description)
    {
        var sut = CreateSut();

        await sut.ExecuteAsync(_authorId, _workspaceId, Request(description: description));

        Assert.Null(CaptureStoredTask().Description);
    }

    [Fact]
    public async Task ExecuteAsync_WithDatesOfDifferentKinds_StoresThemAsUtc()
    {
        var sut = CreateSut();
        var planned = new DateTime(2026, 12, 1, 8, 0, 0, DateTimeKind.Unspecified);
        var due = new DateTime(2026, 12, 2, 8, 0, 0, DateTimeKind.Utc);

        await sut.ExecuteAsync(_authorId, _workspaceId, Request(plannedAt: planned, dueAt: due));

        var stored = CaptureStoredTask();
        Assert.Equal(
            (DateTimeKind.Utc, planned, DateTimeKind.Utc, due),
            (stored.PlannedAt?.Kind, stored.PlannedAt, stored.DueAt?.Kind, stored.DueAt));
    }

    [Fact]
    public async Task ExecuteAsync_WithLocalDate_ConvertsItToUtc()
    {
        var sut = CreateSut();
        var local = new DateTime(2026, 12, 1, 8, 0, 0, DateTimeKind.Local);

        await sut.ExecuteAsync(_authorId, _workspaceId, Request(plannedAt: local));

        var stored = CaptureStoredTask();
        Assert.Equal((DateTimeKind.Utc, local.ToUniversalTime()), (stored.PlannedAt?.Kind, stored.PlannedAt));
    }

    [Fact]
    public async Task ExecuteAsync_WithoutDates_StoresNoDates()
    {
        var sut = CreateSut();

        await sut.ExecuteAsync(_authorId, _workspaceId, Request());

        var stored = CaptureStoredTask();
        Assert.Equal((null, null), (stored.PlannedAt, stored.DueAt));
    }

    [Fact]
    public async Task ExecuteAsync_WhenTheWorkspaceIsArchived_ReturnsArchivedAndStoresNothing()
    {
        var sut = CreateSut(WorkspaceStatus.Archived);

        var result = await sut.ExecuteAsync(_authorId, _workspaceId, Request());

        Assert.Equal(CreateTaskOutcome.WorkspaceArchived, result.Outcome);
        _tasks.DidNotReceive().Add(Arg.Any<TaskItem>());
    }

    [Fact]
    public async Task ExecuteAsync_WhenTheWorkspaceDoesNotExist_ReturnsNotFoundAndStoresNothing()
    {
        var sut = CreateSut(status: null);

        var result = await sut.ExecuteAsync(_authorId, _workspaceId, Request());

        Assert.Equal(CreateTaskOutcome.WorkspaceNotFound, result.Outcome);
        _tasks.DidNotReceive().Add(Arg.Any<TaskItem>());
    }

    [Fact]
    public async Task ExecuteAsync_WithValidRequest_ChecksTheWorkspaceAndStoresInASingleTransaction()
    {
        var unitOfWork = Substitute.For<IUnitOfWork>();
        unitOfWork.ExecuteInTransactionAsync(
                Arg.Any<Func<CancellationToken, Task<CreateTaskResult>>>(),
                Arg.Any<CancellationToken>())
            .Returns(call => call.Arg<Func<CancellationToken, Task<CreateTaskResult>>>()(CancellationToken.None));
        var sut = CreateSut(unitOfWork: unitOfWork);

        await sut.ExecuteAsync(_authorId, _workspaceId, Request());

        await unitOfWork.Received(1).ExecuteInTransactionAsync(
            Arg.Any<Func<CancellationToken, Task<CreateTaskResult>>>(),
            Arg.Any<CancellationToken>());
    }
}
