using Life.Domain.Common;

namespace Life.Domain.Agenda;

public class EventRecurrence : BaseEntity
{
    public Guid EventId { get; set; }

    public Event? Event { get; set; }

    public EventRecurrenceFrequency Frequency { get; set; } = EventRecurrenceFrequency.Daily;

    public int Interval { get; set; } = 1;

    public DateTime? EndsAt { get; set; }
}
