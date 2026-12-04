using Life.Domain.Common;

namespace Life.Domain.Tasks;

public class TaskRecurrence : BaseEntity
{
    public Guid TaskId { get; set; }

    public TaskItem? Task { get; set; }

    public TaskRecurrenceFrequency Frequency { get; set; } = TaskRecurrenceFrequency.Daily;

    public int Interval { get; set; } = 1;

    public DateTime? EndsAt { get; set; }
}
