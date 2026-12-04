using System.Text.Json.Serialization;
using Life.Domain.Workspaces;

namespace Life.Application.Workspaces;

public sealed record WorkspaceMemberSummary(
    Guid UserId,
    string Name,
    string? AvatarUrl,
    [property: JsonConverter(typeof(JsonStringEnumConverter<WorkspaceRole>))] WorkspaceRole Role);
