namespace Life.Application.Workspaces;

public sealed record CreateWorkspaceInvitationResult(
    InvitationOutcome Outcome,
    WorkspaceInvitationSummary? Invitation = null);
