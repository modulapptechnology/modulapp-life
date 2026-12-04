using System.Text.Json.Serialization;
using Life.Domain.Tasks;

namespace Life.Application.Tasks;

public sealed record TaskResponse(
    Guid Id,
    string Title,
    string? Description,
    [property: JsonConverter(typeof(JsonStringEnumConverter<TaskItemStatus>))] TaskItemStatus Status,
    [property: JsonConverter(typeof(JsonStringEnumConverter<TaskItemPriority>))] TaskItemPriority Priority,
    DateTime? PlannedAt,
    DateTime? DueAt,
    Guid AuthorId,
    Guid? AssigneeId,
    Guid? ParentTaskId,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    string RowVersion);
