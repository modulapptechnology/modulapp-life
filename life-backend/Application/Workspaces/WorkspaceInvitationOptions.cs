namespace Life.Application.Workspaces;

public sealed record WorkspaceInvitationOptions(TimeSpan TokenLifetime, string AcceptUrl)
{
    public const string SectionName = "WorkspaceInvitations";

    public const string TokenLifetimeDaysKey = "TokenLifetimeDays";

    public const string AcceptUrlKey = "AcceptUrl";

    public const string DefaultAcceptUrl = "http://localhost:8081/invitations/accept";

    public const string TokenQueryName = "token";

    public static readonly TimeSpan DefaultTokenLifetime = TimeSpan.FromDays(7);
}
