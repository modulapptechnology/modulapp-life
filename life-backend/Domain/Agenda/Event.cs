using Life.Domain.Common;
using Life.Domain.Users;
using Life.Domain.Workspaces;

namespace Life.Domain.Agenda;

public class Event : BaseEntity
{
    public string Title { get; set; } = string.Empty;

    public string? Description { get; set; }

    public DateTime StartAt { get; set; }

    public DateTime EndAt { get; set; }

    public bool IsAllDay { get; set; }

    public string TimeZone { get; set; } = "UTC";

    public Guid WorkspaceId { get; set; }

    public Workspace? Workspace { get; set; }

    public Guid AuthorId { get; set; }

    public User? Author { get; set; }

    public Guid? UpdatedById { get; set; }

    public Guid? DeletedById { get; set; }

    public EventRecurrence? Recurrence { get; set; }

    public ICollection<EventTaskLink> TaskLinks { get; set; } = [];
}
