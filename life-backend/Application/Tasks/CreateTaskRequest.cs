using System.Text.Json.Serialization;
using Life.Domain.Tasks;

namespace Life.Application.Tasks;

public sealed record CreateTaskRequest(
    string Title,
    string? Description,
    [property: JsonConverter(typeof(JsonStringEnumConverter<TaskItemPriority>))] TaskItemPriority? Priority,
    DateTime? PlannedAt,
    DateTime? DueAt);
