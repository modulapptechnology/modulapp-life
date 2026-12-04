using System.Text.Json.Serialization;
using Life.Domain.Workspaces;

namespace Life.Application.Workspaces;

public sealed record ChangeMemberRoleRequest(
    [property: JsonConverter(typeof(JsonStringEnumConverter<WorkspaceRole>))] WorkspaceRole Role);
