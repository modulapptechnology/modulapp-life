namespace Life.Application.Workspaces;

public enum InvitationOutcome
{
    Succeeded,
    NotFound,
    InsufficientRole,
    AlreadyMember,
    WorkspaceArchived,
    InvitationUnavailable,
    EmailMismatch,
}
