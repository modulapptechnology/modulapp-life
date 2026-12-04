using Life.Domain.Common;
using Life.Domain.Tasks;

namespace Life.Domain.Agenda;

public class EventTaskLink : BaseEntity
{
    public Guid EventId { get; set; }

    public Event? Event { get; set; }

    public Guid TaskId { get; set; }

    public TaskItem? Task { get; set; }
}
