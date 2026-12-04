using System.Text.Json.Serialization;
using Life.Domain.Workspaces;

namespace Life.Application.Workspaces;

public sealed record WorkspaceInvitationSummary(
    Guid Id,
    string Email,
    [property: JsonConverter(typeof(JsonStringEnumConverter<WorkspaceRole>))] WorkspaceRole Role,
    [property: JsonConverter(typeof(JsonStringEnumConverter<InvitationStatus>))] InvitationStatus Status,
    DateTime ExpiresAt,
    DateTime CreatedAt)
{
    public static WorkspaceInvitationSummary From(WorkspaceInvitation invitation, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(invitation);

        return new WorkspaceInvitationSummary(
            invitation.Id,
            invitation.Email,
            invitation.Role,
            invitation.StatusAt(now),
            invitation.ExpiresAt,
            invitation.CreatedAt);
    }
}
