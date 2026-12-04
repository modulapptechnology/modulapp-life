namespace Life.Application.Tasks;

public enum TaskChangeOutcome
{
    Succeeded,
    NotFound,
    WorkspaceArchived,
    VersionConflict,
    HasSubtasks,
}
