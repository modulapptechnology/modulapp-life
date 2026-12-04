using Life.Domain.Agenda;
using Life.Domain.Tasks;
using Life.Domain.Users;
using Life.Domain.Workspaces;
using Life.Infrastructure.Tests.Support;
using Life.Persistence;
using Life.Support;
using Microsoft.EntityFrameworkCore;

namespace Life.Infrastructure.Tests.Persistence;

[Collection(MigratedDatabaseCollection.Name)]
public class EventPersistenceTests(MigratedDatabaseFixture database)
{
    private static readonly DateTime _start = new(2027, 1, 10, 15, 0, 0, DateTimeKind.Utc);

    private static User NewUser()
    {
        return new User { Email = $"{Guid.NewGuid():N}@life.test", Name = "Test user" };
    }

    private static Event NewEvent(Guid workspaceId, Guid authorId)
    {
        return new Event
        {
            Title = "Team meeting",
            StartAt = _start,
            EndAt = _start.AddHours(1),
            TimeZone = "America/Bogota",
            WorkspaceId = workspaceId,
            AuthorId = authorId,
        };
    }

    private static async Task<(User Author, Workspace Workspace)> SaveWorkspaceAsync(LifeDbContext context)
    {
        var author = NewUser();
        context.Users.Add(author);
        await context.SaveChangesAsync();
        var workspace = new Workspace { Name = "Home", OwnerId = author.Id };
        context.Workspaces.Add(workspace);
        await context.SaveChangesAsync();

        return (author, workspace);
    }

    private static async Task<Event> SaveEventAsync(LifeDbContext context)
    {
        var (author, workspace) = await SaveWorkspaceAsync(context);
        var calendarEvent = NewEvent(workspace.Id, author.Id);
        context.Events.Add(calendarEvent);
        await context.SaveChangesAsync();

        return calendarEvent;
    }

    [RequiresTestDatabaseFact]
    public async Task SaveChangesAsync_WhenAnEventHasARecurrenceAndLinkedTasks_LoadsThemWithTheEvent()
    {
        await using var writer = database.CreateContext();
        var calendarEvent = await SaveEventAsync(writer);
        var task = new TaskItem { Title = "Prepare agenda", WorkspaceId = calendarEvent.WorkspaceId, AuthorId = calendarEvent.AuthorId };
        writer.Tasks.Add(task);
        await writer.SaveChangesAsync();
        writer.EventRecurrences.Add(new EventRecurrence { EventId = calendarEvent.Id, Frequency = EventRecurrenceFrequency.Weekly });
        writer.EventTaskLinks.Add(new EventTaskLink { EventId = calendarEvent.Id, TaskId = task.Id });
        await writer.SaveChangesAsync();

        await using var reader = database.CreateContext();
        var stored = await reader.Events
            .Include(candidate => candidate.Recurrence)
            .Include(candidate => candidate.TaskLinks)
            .AsNoTracking()
            .SingleAsync(candidate => candidate.Id == calendarEvent.Id);

        Assert.Equal(
            (EventRecurrenceFrequency.Weekly, 1, "America/Bogota", _start),
            (stored.Recurrence!.Frequency, stored.TaskLinks.Count, stored.TimeZone, stored.StartAt));
    }

    [RequiresTestDatabaseFact]
    public async Task SaveChangesAsync_WhenTheEventEndsWhereItStarts_AcceptsTheEvent()
    {
        await using var context = database.CreateContext();
        var (author, workspace) = await SaveWorkspaceAsync(context);
        var calendarEvent = NewEvent(workspace.Id, author.Id);
        calendarEvent.EndAt = calendarEvent.StartAt;
        context.Events.Add(calendarEvent);

        var saved = await context.SaveChangesAsync();

        Assert.Equal(1, saved);
    }

    [RequiresTestDatabaseFact]
    public async Task SaveChangesAsync_WhenTheEventHasNoWorkspace_RejectsTheEvent()
    {
        await using var context = database.CreateContext();
        var (author, _) = await SaveWorkspaceAsync(context);
        context.Events.Add(NewEvent(Guid.Empty, author.Id));

        await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
    }

    [RequiresTestDatabaseFact]
    public async Task SaveChangesAsync_WhenTheWorkspaceDoesNotExist_RejectsTheEvent()
    {
        await using var context = database.CreateContext();
        var (author, _) = await SaveWorkspaceAsync(context);
        context.Events.Add(NewEvent(Guid.NewGuid(), author.Id));

        await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
    }

    [RequiresTestDatabaseFact]
    public async Task SaveChangesAsync_WhenTheEventHasNoAuthor_RejectsTheEvent()
    {
        await using var context = database.CreateContext();
        var (_, workspace) = await SaveWorkspaceAsync(context);
        context.Events.Add(NewEvent(workspace.Id, Guid.Empty));

        await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
    }

    [RequiresTestDatabaseFact]
    public async Task SaveChangesAsync_WhenTheEndIsBeforeTheStart_RejectsTheEvent()
    {
        await using var context = database.CreateContext();
        var (author, workspace) = await SaveWorkspaceAsync(context);
        var calendarEvent = NewEvent(workspace.Id, author.Id);
        calendarEvent.EndAt = calendarEvent.StartAt.AddMinutes(-1);
        context.Events.Add(calendarEvent);

        await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
    }

    [RequiresTestDatabaseFact]
    public async Task SaveChangesAsync_WhenTheTimeZoneIsMissing_RejectsTheEvent()
    {
        await using var context = database.CreateContext();
        var (author, workspace) = await SaveWorkspaceAsync(context);
        var calendarEvent = NewEvent(workspace.Id, author.Id);
        calendarEvent.TimeZone = null!;
        context.Events.Add(calendarEvent);

        await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
    }

    [RequiresTestDatabaseFact]
    public async Task SaveChangesAsync_WhenTheRecurrenceIntervalIsLessThanOne_RejectsTheRecurrence()
    {
        await using var context = database.CreateContext();
        var calendarEvent = await SaveEventAsync(context);
        context.EventRecurrences.Add(new EventRecurrence { EventId = calendarEvent.Id, Interval = 0 });

        await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
    }

    [RequiresTestDatabaseFact]
    public async Task SaveChangesAsync_WhenTheRecurrenceFrequencyIsNotAKnownValue_RejectsTheRecurrence()
    {
        await using var context = database.CreateContext();
        var calendarEvent = await SaveEventAsync(context);
        context.EventRecurrences.Add(new EventRecurrence { EventId = calendarEvent.Id, Frequency = (EventRecurrenceFrequency)99 });

        await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
    }

    [RequiresTestDatabaseFact]
    public async Task SaveChangesAsync_WhenTheEventAlreadyHasARecurrence_RejectsASecondOne()
    {
        await using var context = database.CreateContext();
        var calendarEvent = await SaveEventAsync(context);
        context.EventRecurrences.Add(new EventRecurrence { EventId = calendarEvent.Id });
        await context.SaveChangesAsync();
        await using var other = database.CreateContext();
        other.EventRecurrences.Add(new EventRecurrence { EventId = calendarEvent.Id });

        await Assert.ThrowsAsync<DbUpdateException>(() => other.SaveChangesAsync());
    }

    [RequiresTestDatabaseFact]
    public async Task SaveChangesAsync_WhenTheEventIsAlreadyLinkedToTheTask_RejectsTheDuplicate()
    {
        await using var context = database.CreateContext();
        var calendarEvent = await SaveEventAsync(context);
        var task = new TaskItem { Title = "Prepare agenda", WorkspaceId = calendarEvent.WorkspaceId, AuthorId = calendarEvent.AuthorId };
        context.Tasks.Add(task);
        await context.SaveChangesAsync();
        context.EventTaskLinks.Add(new EventTaskLink { EventId = calendarEvent.Id, TaskId = task.Id });
        await context.SaveChangesAsync();
        context.EventTaskLinks.Add(new EventTaskLink { EventId = calendarEvent.Id, TaskId = task.Id });

        await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
    }

    [RequiresTestDatabaseFact]
    public async Task SaveChangesAsync_WhenTheLinkedTaskDoesNotExist_RejectsTheLink()
    {
        await using var context = database.CreateContext();
        var calendarEvent = await SaveEventAsync(context);
        context.EventTaskLinks.Add(new EventTaskLink { EventId = calendarEvent.Id, TaskId = Guid.NewGuid() });

        await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
    }

    [RequiresTestDatabaseFact]
    public async Task SaveChangesAsync_WhenAnEventIsCreated_AssignsTheSyncVersionWithTheTrigger()
    {
        await using var context = database.CreateContext();
        var calendarEvent = await SaveEventAsync(context);

        var syncVersion = calendarEvent.SyncVersion;

        Assert.True(syncVersion > 0);
    }

    [RequiresTestDatabaseFact]
    public async Task Query_WhenFilteringTheWorkspaceByARangeOfDates_UsesTheEventIndexes()
    {
        await using var context = database.CreateContext();
        var calendarEvent = await SaveEventAsync(context);
        var connection = context.Database.GetDbConnection();
        await connection.OpenAsync();
        await using var disableScan = connection.CreateCommand();
        disableScan.CommandText = "SET enable_seqscan = off";
        await disableScan.ExecuteNonQueryAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = $"""
            EXPLAIN SELECT "Id" FROM "Events"
            WHERE "WorkspaceId" = '{calendarEvent.WorkspaceId}'
              AND "StartAt" < '2027-02-01T00:00:00Z' AND "EndAt" > '2027-01-01T00:00:00Z';
            """;

        var plan = new List<string>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            plan.Add(reader.GetString(0));
        }

        Assert.Contains(plan, line => line.Contains("IX_Events_WorkspaceId_"));
    }
}
