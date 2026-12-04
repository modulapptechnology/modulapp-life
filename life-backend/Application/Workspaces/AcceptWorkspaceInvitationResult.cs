namespace Life.Application.Workspaces;

public sealed record AcceptWorkspaceInvitationResult(InvitationOutcome Outcome, Guid? WorkspaceId = null);
