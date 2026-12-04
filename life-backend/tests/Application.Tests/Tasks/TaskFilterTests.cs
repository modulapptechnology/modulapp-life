using Life.Application.Tasks;
using Life.Domain.Tasks;

namespace Life.Application.Tests.Tasks;

public class TaskFilterTests
{
    private static readonly Guid _assigneeId = Guid.Parse("44444444-4444-4444-4444-444444444444");

    private static readonly DateTime _day = new(2026, 12, 10, 8, 0, 0, DateTimeKind.Utc);

    private static readonly List<TaskItem> _tasks =
    [
        new() { Title = "A", Status = TaskItemStatus.Todo, Priority = TaskItemPriority.Low, DueAt = _day },
        new()
        {
            Title = "B",
            Status = TaskItemStatus.Done,
            Priority = TaskItemPriority.High,
            AssigneeId = _assigneeId,
            PlannedAt = _day,
            DueAt = _day.AddDays(5),
        },
        new() { Title = "C", Status = TaskItemStatus.Done, Priority = TaskItemPriority.Low },
    ];

    private static ListTasksRequest Request(
        TaskItemStatus? status = null,
        TaskItemPriority? priority = null,
        Guid? assigneeId = null,
        DateTime? plannedFrom = null,
        DateTime? plannedTo = null,
        DateTime? dueFrom = null,
        DateTime? dueTo = null)
    {
        return new ListTasksRequest(status, priority, assigneeId, plannedFrom, plannedTo, dueFrom, dueTo, null, null);
    }

    private static string[] Titles(ListTasksRequest request)
    {
        return TaskFilter.Apply(_tasks.AsQueryable(), request).Select(task => task.Title).ToArray();
    }

    [Fact]
    public void Apply_WithoutFilters_KeepsEveryTask()
    {
        var request = Request();

        var titles = Titles(request);

        Assert.Equal(["A", "B", "C"], titles);
    }

    [Fact]
    public void Apply_ByStatus_KeepsOnlyThatStatus()
    {
        var request = Request(status: TaskItemStatus.Done);

        var titles = Titles(request);

        Assert.Equal(["B", "C"], titles);
    }

    [Fact]
    public void Apply_ByStatusAndPriority_KeepsTheTasksThatMatchBoth()
    {
        var request = Request(TaskItemStatus.Done, TaskItemPriority.Low);

        var titles = Titles(request);

        Assert.Equal(["C"], titles);
    }

    [Fact]
    public void Apply_ByAssignee_KeepsOnlyTheTasksOfThatPerson()
    {
        var request = Request(assigneeId: _assigneeId);

        var titles = Titles(request);

        Assert.Equal(["B"], titles);
    }

    [Fact]
    public void Apply_ByDueRange_IncludesBothLimitsAndSkipsTasksWithoutDueDate()
    {
        var request = Request(dueFrom: _day, dueTo: _day.AddDays(5));

        var titles = Titles(request);

        Assert.Equal(["A", "B"], titles);
    }

    [Fact]
    public void Apply_ByPlannedFrom_SkipsTasksWithoutPlannedDate()
    {
        var request = Request(plannedFrom: _day);

        var titles = Titles(request);

        Assert.Equal(["B"], titles);
    }

    [Fact]
    public void Apply_ByPlannedTo_KeepsTasksPlannedUpToThatDate()
    {
        var request = Request(plannedTo: _day.AddDays(-1));

        var titles = Titles(request);

        Assert.Empty(titles);
    }
}
