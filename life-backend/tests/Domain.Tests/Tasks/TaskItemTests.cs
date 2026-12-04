using Life.Domain.Common;
using Life.Domain.Tasks;

namespace Life.Domain.Tests.Tasks;

public class TaskItemTests
{
    [Fact]
    public void New_WithoutAssigningValues_IsATodoTaskOfMediumPriorityWithoutDatesOrRelations()
    {
        var task = new TaskItem();

        var state = (task.Status, task.Priority, task.PlannedAt, task.DueAt, task.AssigneeId, task.ParentTaskId);

        Assert.Equal((TaskItemStatus.Todo, TaskItemPriority.Medium, null, null, null, null), state);
    }

    [Fact]
    public void New_WithoutAssigningValues_HasNoSubtasksRecurrenceOrLinks()
    {
        var task = new TaskItem();

        var relations = (task.Subtasks.Count, task.Recurrence, task.Links.Count);

        Assert.Equal((0, null, 0), relations);
    }

    [Fact]
    public void New_WhenARecurrenceIsCreatedWithoutValues_RepeatsDailyEveryOccurrence()
    {
        var recurrence = new TaskRecurrence();

        var rule = (recurrence.Frequency, recurrence.Interval, recurrence.EndsAt);

        Assert.Equal((TaskRecurrenceFrequency.Daily, 1, null), rule);
    }

    [Fact]
    public void Type_WhenDeclared_EveryTaskEntityInheritsFromTheBaseEntity()
    {
        var entityTypes = new[] { typeof(TaskItem), typeof(TaskRecurrence), typeof(TaskLink) };

        var allInherit = entityTypes.All(entityType => typeof(BaseEntity).IsAssignableFrom(entityType));

        Assert.True(allInherit);
    }
}
