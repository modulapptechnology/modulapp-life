using Life.Application.Tasks;
using Life.Domain.Tasks;
using Life.Domain.Users;
using Life.Domain.Workspaces;
using Life.Infrastructure.Tests.Support;
using Life.Persistence;
using Life.Support;
using Microsoft.EntityFrameworkCore;

namespace Life.Infrastructure.Tests.Persistence;

[Collection(MigratedDatabaseCollection.Name)]
public class TaskPersistenceTests(MigratedDatabaseFixture database)
{
    private static User NewUser()
    {
        return new User { Email = $"{Guid.NewGuid():N}@life.test", Name = "Test user" };
    }

    private static TaskItem NewTask(Guid workspaceId, Guid authorId)
    {
        return new TaskItem { Title = "Buy groceries", WorkspaceId = workspaceId, AuthorId = authorId };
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

    private static async Task<TaskItem> SaveTaskAsync(LifeDbContext context)
    {
        var (author, workspace) = await SaveWorkspaceAsync(context);
        var task = NewTask(workspace.Id, author.Id);
        context.Tasks.Add(task);
        await context.SaveChangesAsync();

        return task;
    }

    [RequiresTestDatabaseFact]
    public async Task SaveChangesAsync_WhenATaskHasSubtasksRecurrenceAndLinks_LoadsThemWithTheTask()
    {
        await using var writer = database.CreateContext();
        var parent = await SaveTaskAsync(writer);
        var subtask = NewTask(parent.WorkspaceId, parent.AuthorId);
        subtask.ParentTaskId = parent.Id;
        subtask.AssigneeId = parent.AuthorId;
        writer.Tasks.Add(subtask);
        writer.TaskRecurrences.Add(new TaskRecurrence { TaskId = parent.Id, Frequency = TaskRecurrenceFrequency.Weekly });
        writer.TaskLinks.Add(new TaskLink { TaskId = parent.Id, TargetType = TaskLinkTarget.Project, TargetId = Guid.NewGuid() });
        await writer.SaveChangesAsync();

        await using var reader = database.CreateContext();
        var stored = await reader.Tasks
            .Include(candidate => candidate.Subtasks)
            .Include(candidate => candidate.Recurrence)
            .Include(candidate => candidate.Links)
            .AsNoTracking()
            .SingleAsync(candidate => candidate.Id == parent.Id);

        Assert.Equal(
            (1, TaskRecurrenceFrequency.Weekly, 1),
            (stored.Subtasks.Count, stored.Recurrence!.Frequency, stored.Links.Count));
    }

    [RequiresTestDatabaseFact]
    public async Task SaveChangesAsync_WhenTheTaskHasNoWorkspace_RejectsTheTask()
    {
        await using var context = database.CreateContext();
        var (author, _) = await SaveWorkspaceAsync(context);
        context.Tasks.Add(NewTask(Guid.Empty, author.Id));

        await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
    }

    [RequiresTestDatabaseFact]
    public async Task SaveChangesAsync_WhenTheWorkspaceDoesNotExist_RejectsTheTask()
    {
        await using var context = database.CreateContext();
        var (author, _) = await SaveWorkspaceAsync(context);
        context.Tasks.Add(NewTask(Guid.NewGuid(), author.Id));

        await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
    }

    [RequiresTestDatabaseFact]
    public async Task SaveChangesAsync_WhenTheTaskHasNoAuthor_RejectsTheTask()
    {
        await using var context = database.CreateContext();
        var (_, workspace) = await SaveWorkspaceAsync(context);
        context.Tasks.Add(NewTask(workspace.Id, Guid.Empty));

        await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
    }

    [RequiresTestDatabaseFact]
    public async Task SaveChangesAsync_WhenTheStatusIsNotAKnownValue_RejectsTheTask()
    {
        await using var context = database.CreateContext();
        var (author, workspace) = await SaveWorkspaceAsync(context);
        var task = NewTask(workspace.Id, author.Id);
        task.Status = (TaskItemStatus)99;
        context.Tasks.Add(task);

        await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
    }

    [RequiresTestDatabaseFact]
    public async Task SaveChangesAsync_WhenThePriorityIsNotAKnownValue_RejectsTheTask()
    {
        await using var context = database.CreateContext();
        var (author, workspace) = await SaveWorkspaceAsync(context);
        var task = NewTask(workspace.Id, author.Id);
        task.Priority = (TaskItemPriority)99;
        context.Tasks.Add(task);

        await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
    }

    [RequiresTestDatabaseFact]
    public async Task SaveChangesAsync_WhenTheDueDateIsBeforeThePlannedDate_RejectsTheTask()
    {
        await using var context = database.CreateContext();
        var (author, workspace) = await SaveWorkspaceAsync(context);
        var task = NewTask(workspace.Id, author.Id);
        task.PlannedAt = DateTime.UtcNow.AddDays(2);
        task.DueAt = DateTime.UtcNow.AddDays(1);
        context.Tasks.Add(task);

        await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
    }

    [RequiresTestDatabaseFact]
    public async Task SaveChangesAsync_WhenTheTaskIsItsOwnParent_RejectsTheTask()
    {
        await using var context = database.CreateContext();
        var task = await SaveTaskAsync(context);
        task.ParentTaskId = task.Id;

        await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
    }

    [RequiresTestDatabaseFact]
    public async Task SaveChangesAsync_WhenTheRecurrenceIntervalIsLessThanOne_RejectsTheRecurrence()
    {
        await using var context = database.CreateContext();
        var task = await SaveTaskAsync(context);
        context.TaskRecurrences.Add(new TaskRecurrence { TaskId = task.Id, Interval = 0 });

        await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
    }

    [RequiresTestDatabaseFact]
    public async Task SaveChangesAsync_WhenTheTaskAlreadyHasARecurrence_RejectsASecondOne()
    {
        await using var context = database.CreateContext();
        var task = await SaveTaskAsync(context);
        context.TaskRecurrences.Add(new TaskRecurrence { TaskId = task.Id });
        await context.SaveChangesAsync();
        await using var other = database.CreateContext();
        other.TaskRecurrences.Add(new TaskRecurrence { TaskId = task.Id });

        await Assert.ThrowsAsync<DbUpdateException>(() => other.SaveChangesAsync());
    }

    [RequiresTestDatabaseFact]
    public async Task SaveChangesAsync_WhenTheTaskIsAlreadyLinkedToTheTarget_RejectsTheDuplicate()
    {
        await using var context = database.CreateContext();
        var task = await SaveTaskAsync(context);
        var targetId = Guid.NewGuid();
        context.TaskLinks.Add(new TaskLink { TaskId = task.Id, TargetType = TaskLinkTarget.Event, TargetId = targetId });
        await context.SaveChangesAsync();
        context.TaskLinks.Add(new TaskLink { TaskId = task.Id, TargetType = TaskLinkTarget.Event, TargetId = targetId });

        await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
    }

    [RequiresTestDatabaseFact]
    public async Task Remove_WhenTheTaskIsDeleted_KeepsTheRowMarkedAsDeletedByTheUser()
    {
        await using var context = database.CreateContext();
        var task = await SaveTaskAsync(context);
        var repository = new TaskRepository(context);
        var stored = await repository.FindAsync(task.WorkspaceId, task.Id);
        stored!.DeletedById = task.AuthorId;
        repository.Remove(stored);

        await context.SaveChangesAsync();

        await using var reader = database.CreateContext();
        var row = await reader.Tasks.IgnoreQueryFilters().AsNoTracking().SingleAsync(candidate => candidate.Id == task.Id);
        Assert.Equal((true, task.AuthorId, null), (row.IsDeleted, row.DeletedById, await new TaskRepository(reader).FindAsync(task.WorkspaceId, task.Id)));
    }

    [RequiresTestDatabaseFact]
    public async Task FindAsync_WhenTheTaskBelongsToAnotherWorkspace_ReturnsNull()
    {
        await using var context = database.CreateContext();
        var task = await SaveTaskAsync(context);
        var repository = new TaskRepository(context);

        var found = await repository.FindAsync(Guid.NewGuid(), task.Id);

        Assert.Null(found);
    }

    [RequiresTestDatabaseFact]
    public async Task ListAsync_WithStatusFilterAndPaging_ReturnsTheSliceAndTheTotalOfTheWorkspace()
    {
        await using var context = database.CreateContext();
        var (author, workspace) = await SaveWorkspaceAsync(context);
        var (_, otherWorkspace) = await SaveWorkspaceAsync(context);
        context.Tasks.AddRange(
            new TaskItem { Title = "A", Status = TaskItemStatus.Done, WorkspaceId = workspace.Id, AuthorId = author.Id },
            new TaskItem { Title = "B", Status = TaskItemStatus.Done, WorkspaceId = workspace.Id, AuthorId = author.Id },
            new TaskItem { Title = "C", Status = TaskItemStatus.Todo, WorkspaceId = workspace.Id, AuthorId = author.Id },
            new TaskItem { Title = "D", Status = TaskItemStatus.Done, WorkspaceId = otherWorkspace.Id, AuthorId = author.Id });
        await context.SaveChangesAsync();
        var repository = new TaskRepository(context);
        var request = new ListTasksRequest(TaskItemStatus.Done, null, null, null, null, null, null, 2, 1);

        var page = await repository.ListAsync(workspace.Id, request);

        Assert.Equal((2, 1, 2), (page.TotalCount, page.Items.Count, page.Page));
    }
}
