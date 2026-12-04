using Life.Domain.Common;
using Life.Domain.Users;
using Life.Domain.Workspaces;

namespace Life.Domain.Tasks;

public class TaskItem : BaseEntity
{
    public string Title { get; set; } = string.Empty;

    public string? Description { get; set; }

    public TaskItemStatus Status { get; set; } = TaskItemStatus.Todo;

    public TaskItemPriority Priority { get; set; } = TaskItemPriority.Medium;

    public DateTime? PlannedAt { get; set; }

    public DateTime? DueAt { get; set; }

    public Guid WorkspaceId { get; set; }

    public Workspace? Workspace { get; set; }

    public Guid AuthorId { get; set; }

    public User? Author { get; set; }

    public Guid? UpdatedById { get; set; }

    public Guid? DeletedById { get; set; }

    public Guid? AssigneeId { get; set; }

    public User? Assignee { get; set; }

    public Guid? ParentTaskId { get; set; }

    public TaskItem? ParentTask { get; set; }

    public ICollection<TaskItem> Subtasks { get; set; } = [];

    public TaskRecurrence? Recurrence { get; set; }

    public ICollection<TaskLink> Links { get; set; } = [];
}
