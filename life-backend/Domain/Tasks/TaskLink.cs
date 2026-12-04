using Life.Domain.Common;

namespace Life.Domain.Tasks;

public class TaskLink : BaseEntity
{
    public Guid TaskId { get; set; }

    public TaskItem? Task { get; set; }

    public TaskLinkTarget TargetType { get; set; }

    public Guid TargetId { get; set; }
}
