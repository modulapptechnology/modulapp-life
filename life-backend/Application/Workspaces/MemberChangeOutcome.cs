namespace Life.Application.Workspaces;

public enum MemberChangeOutcome
{
    Succeeded,
    NotFound,
    InsufficientRole,
    OwnerProtected,
    SelfChange,
    VersionConflict,
}
