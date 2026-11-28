using System.Text.Json;
using System.Text.Json.Serialization;

namespace Life.Application.Sync;

public sealed record SyncChange(
    string EntityType,
    Guid EntityId,
    bool IsDeleted,
    string RowVersion,
    [property: JsonIgnore] long SyncVersion,
    JsonElement? Data);
