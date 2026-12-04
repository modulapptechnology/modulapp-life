using Life.Application.Agenda;
using Life.Application.Audit;
using Life.Application.Common;
using Life.Application.Tests.Support;
using Life.Application.Workspaces;
using Life.Domain.Agenda;
using Life.Domain.Audit;
using Life.Domain.Workspaces;
using NSubstitute;

namespace Life.Application.Tests.Agenda;

public class CreateEventTests
{
    private static readonly Guid _authorId = Guid.Parse("11111111-1111-1111-1111-111111111111");

    private static readonly Guid _workspaceId = Guid.Parse("22222222-2222-2222-2222-222222222222");

    private static readonly DateTime _start = new(2026, 12, 1, 8, 0, 0, DateTimeKind.Utc);

    private readonly IWorkspaceRepository _workspaces = Substitute.For<IWorkspaceRepository>();

    private readonly IEventRepository _events = Substitute.For<IEventRepository>();

    private readonly IAuditLog _audit = Substitute.For<IAuditLog>();

    private CreateEvent CreateSut(WorkspaceStatus? status = WorkspaceStatus.Active, IUnitOfWork? unitOfWork = null)
    {
        Workspace? workspace = status is null ? null : new Workspace { Id = _workspaceId, Status = status.Value };
        _workspaces.FindAsync(_workspaceId, Arg.Any<CancellationToken>()).Returns(workspace);

        return new CreateEvent(_workspaces, _events, unitOfWork ?? new PassThroughUnitOfWork(), _audit);
    }

    private Event CaptureStoredEvent()
    {
        return (Event)_events.ReceivedCalls()
            .Single(call => call.GetMethodInfo().Name == nameof(IEventRepository.Add))
            .GetArguments()[0]!;
    }

    private static CreateEventRequest Request(
        string title = "Planning",
        string? description = null,
        DateTime? startAt = null,
        DateTime? endAt = null,
        string? timeZone = null)
    {
        return new CreateEventRequest(title, description, startAt ?? _start, endAt ?? _start.AddHours(1), timeZone);
    }

    [Fact]
    public async Task ExecuteAsync_WithValidRequest_StoresTheEventInTheWorkspaceWithTheAuthor()
    {
        var sut = CreateSut();

        await sut.ExecuteAsync(
            _authorId,
            _workspaceId,
            Request("  Planning  ", "  Quarterly review  ", timeZone: "America/Bogota"));

        var stored = CaptureStoredEvent();
        Assert.Equal(
            ("Planning", "Quarterly review", "America/Bogota", _workspaceId, _authorId),
            (stored.Title, stored.Description, stored.TimeZone, stored.WorkspaceId, stored.AuthorId));
    }

    [Fact]
    public async Task ExecuteAsync_WithoutTimeZone_StoresUtcAsTheTimeZone()
    {
        var sut = CreateSut();

        await sut.ExecuteAsync(_authorId, _workspaceId, Request());

        Assert.Equal("UTC", CaptureStoredEvent().TimeZone);
    }

    [Fact]
    public async Task ExecuteAsync_WithValidRequest_StoresAnEventWithoutAllDayFlagOrRecurrence()
    {
        var sut = CreateSut();

        await sut.ExecuteAsync(_authorId, _workspaceId, Request());

        var stored = CaptureStoredEvent();
        Assert.Equal((false, null), (stored.IsAllDay, stored.Recurrence));
    }

    [Fact]
    public async Task ExecuteAsync_WithValidRequest_ReturnsCreatedWithTheIdOfTheStoredEvent()
    {
        var generatedId = Guid.NewGuid();
        _events.When(repository => repository.Add(Arg.Any<Event>()))
            .Do(call => call.Arg<Event>().Id = generatedId);
        var sut = CreateSut();

        var result = await sut.ExecuteAsync(_authorId, _workspaceId, Request());

        Assert.Equal((CreateEventOutcome.Created, generatedId), (result.Outcome, result.Event?.Id));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task ExecuteAsync_WithBlankDescription_StoresNoDescription(string? description)
    {
        var sut = CreateSut();

        await sut.ExecuteAsync(_authorId, _workspaceId, Request(description: description));

        Assert.Null(CaptureStoredEvent().Description);
    }

    [Fact]
    public async Task ExecuteAsync_WithDatesOfDifferentKinds_StoresThemAsUtc()
    {
        var sut = CreateSut();
        var start = new DateTime(2026, 12, 1, 8, 0, 0, DateTimeKind.Unspecified);
        var end = new DateTime(2026, 12, 1, 9, 0, 0, DateTimeKind.Utc);

        await sut.ExecuteAsync(_authorId, _workspaceId, Request(startAt: start, endAt: end));

        var stored = CaptureStoredEvent();
        Assert.Equal(
            (DateTimeKind.Utc, start, DateTimeKind.Utc, end),
            (stored.StartAt.Kind, stored.StartAt, stored.EndAt.Kind, stored.EndAt));
    }

    [Fact]
    public async Task ExecuteAsync_WithLocalDate_ConvertsItToUtc()
    {
        var sut = CreateSut();
        var local = new DateTime(2026, 12, 1, 8, 0, 0, DateTimeKind.Local);

        await sut.ExecuteAsync(_authorId, _workspaceId, Request(startAt: local, endAt: local.AddHours(1)));

        var stored = CaptureStoredEvent();
        Assert.Equal((DateTimeKind.Utc, local.ToUniversalTime()), (stored.StartAt.Kind, stored.StartAt));
    }

    [Fact]
    public async Task ExecuteAsync_WhenTheWorkspaceIsArchived_ReturnsArchivedAndStoresNothing()
    {
        var sut = CreateSut(WorkspaceStatus.Archived);

        var result = await sut.ExecuteAsync(_authorId, _workspaceId, Request());

        Assert.Equal(CreateEventOutcome.WorkspaceArchived, result.Outcome);
        _events.DidNotReceive().Add(Arg.Any<Event>());
    }

    [Fact]
    public async Task ExecuteAsync_WhenTheWorkspaceDoesNotExist_ReturnsNotFoundAndStoresNothing()
    {
        var sut = CreateSut(status: null);

        var result = await sut.ExecuteAsync(_authorId, _workspaceId, Request());

        Assert.Equal(CreateEventOutcome.WorkspaceNotFound, result.Outcome);
        _events.DidNotReceive().Add(Arg.Any<Event>());
    }

    [Fact]
    public async Task ExecuteAsync_WithValidRequest_RecordsTheCreation()
    {
        var generatedId = Guid.NewGuid();
        _events.When(repository => repository.Add(Arg.Any<Event>()))
            .Do(call => call.Arg<Event>().Id = generatedId);
        var sut = CreateSut();

        await sut.ExecuteAsync(_authorId, _workspaceId, Request());

        _audit.Received(1).Record(new AuditEntry(
            AuditAction.EventCreated,
            AuditResourceType.Event,
            generatedId,
            _authorId,
            _workspaceId,
            AuditOutcome.Succeeded));
    }

    [Fact]
    public async Task ExecuteAsync_WhenTheWorkspaceIsArchived_DoesNotRecordAnything()
    {
        var sut = CreateSut(WorkspaceStatus.Archived);

        await sut.ExecuteAsync(_authorId, _workspaceId, Request());

        _audit.DidNotReceiveWithAnyArgs().Record(default!);
    }

    [Fact]
    public async Task ExecuteAsync_WithValidRequest_ChecksTheWorkspaceAndStoresInASingleTransaction()
    {
        var unitOfWork = Substitute.For<IUnitOfWork>();
        unitOfWork.ExecuteInTransactionAsync(
                Arg.Any<Func<CancellationToken, Task<CreateEventResult>>>(),
                Arg.Any<CancellationToken>())
            .Returns(call => call.Arg<Func<CancellationToken, Task<CreateEventResult>>>()(CancellationToken.None));
        var sut = CreateSut(unitOfWork: unitOfWork);

        await sut.ExecuteAsync(_authorId, _workspaceId, Request());

        await unitOfWork.Received(1).ExecuteInTransactionAsync(
            Arg.Any<Func<CancellationToken, Task<CreateEventResult>>>(),
            Arg.Any<CancellationToken>());
    }
}
