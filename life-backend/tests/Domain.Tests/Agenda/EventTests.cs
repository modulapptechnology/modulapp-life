using Life.Domain.Agenda;
using Life.Domain.Common;

namespace Life.Domain.Tests.Agenda;

public class EventTests
{
    [Fact]
    public void New_WithoutAssigningValues_IsATimedUtcEventWithoutDescriptionOrAuditUsers()
    {
        var calendarEvent = new Event();

        var state = (
            calendarEvent.IsAllDay,
            calendarEvent.TimeZone,
            calendarEvent.Description,
            calendarEvent.UpdatedById,
            calendarEvent.DeletedById);

        Assert.Equal((false, "UTC", null, null, null), state);
    }

    [Fact]
    public void New_WithoutAssigningValues_HasNoRecurrenceOrLinkedTasks()
    {
        var calendarEvent = new Event();

        var relations = (calendarEvent.Recurrence, calendarEvent.TaskLinks.Count);

        Assert.Equal((null, 0), relations);
    }

    [Fact]
    public void New_WhenARecurrenceIsCreatedWithoutValues_RepeatsDailyEveryOccurrence()
    {
        var recurrence = new EventRecurrence();

        var rule = (recurrence.Frequency, recurrence.Interval, recurrence.EndsAt);

        Assert.Equal((EventRecurrenceFrequency.Daily, 1, null), rule);
    }

    [Fact]
    public void Type_WhenDeclared_EveryAgendaEntityInheritsFromTheBaseEntity()
    {
        var entityTypes = new[] { typeof(Event), typeof(EventRecurrence), typeof(EventTaskLink) };

        var allInherit = entityTypes.All(entityType => typeof(BaseEntity).IsAssignableFrom(entityType));

        Assert.True(allInherit);
    }
}
