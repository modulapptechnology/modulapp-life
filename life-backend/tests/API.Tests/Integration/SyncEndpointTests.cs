using System.Net;
using System.Net.Http.Json;
using Life.API.Tests.Support;
using Life.Application.Sync;
using Life.Domain.Sync;
using Life.Support;
using Microsoft.EntityFrameworkCore;

namespace Life.API.Tests.Integration;

[Collection(DatabaseApiCollection.Name)]
public class SyncEndpointTests(DatabaseApiFactory api)
{
    [RequiresTestDatabaseFact]
    public async Task Sync_AsAMemberWithoutCursor_Returns200WithTheWorkspaceChange()
    {
        var owner = await TestAccount.SignUpAsync(api);
        var id = await TestWorkspaces.CreateAsync(owner, "Synced");

        var response = await owner.Client.PostAsJsonAsync(
            Route(id),
            new { operations = Array.Empty<object>() });

        var body = await response.Content.ReadFromJsonAsync<SyncResponse>();
        var change = Assert.Single(body!.Changes);
        Assert.Equal(
            (HttpStatusCode.OK, "workspace", id, false, false),
            (
                response.StatusCode,
                change.EntityType,
                change.EntityId,
                body.HasMore,
                string.IsNullOrEmpty(body.NextCursor)));
    }

    [RequiresTestDatabaseFact]
    public async Task Sync_WithAnOperationOnAReadOnlyEntity_RejectsItAndStoresItInTheLog()
    {
        var owner = await TestAccount.SignUpAsync(api);
        var id = await TestWorkspaces.CreateAsync(owner, "Synced");
        var operationId = Guid.NewGuid();

        var response = await owner.Client.PostAsJsonAsync(Route(id), UpdateOperation(operationId, id));

        var body = await response.Content.ReadFromJsonAsync<SyncResponse>();
        await using var context = api.CreateContext();
        Assert.Equal(
            (HttpStatusCode.OK, SyncOperationStatus.Rejected, 1, "Synced"),
            (
                response.StatusCode,
                Assert.Single(body!.Results).Status,
                await context.SyncOperationLogs.CountAsync(entry => entry.OperationId == operationId),
                (await TestWorkspaces.ReadAsync(api, id)).Name));
    }

    [RequiresTestDatabaseFact]
    public async Task Sync_WithAnInvalidCursor_Returns400()
    {
        var owner = await TestAccount.SignUpAsync(api);
        var id = await TestWorkspaces.CreateAsync(owner, "Synced");

        var response = await owner.Client.PostAsJsonAsync(
            Route(id),
            new { cursor = "invalid", operations = Array.Empty<object>() });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [RequiresTestDatabaseFact]
    public async Task Sync_OnAWorkspaceOfAnotherUser_Returns404AndStoresNothing()
    {
        var owner = await TestAccount.SignUpAsync(api);
        var outsider = await TestAccount.SignUpAsync(api);
        var id = await TestWorkspaces.CreateAsync(owner, "Private");
        var operationId = Guid.NewGuid();

        var response = await outsider.Client.PostAsJsonAsync(Route(id), UpdateOperation(operationId, id));

        await using var context = api.CreateContext();
        Assert.Equal(
            (HttpStatusCode.NotFound, 0),
            (
                response.StatusCode,
                await context.SyncOperationLogs.CountAsync(entry => entry.OperationId == operationId)));
    }

    private static string Route(Guid workspaceId)
    {
        return $"/api/v1/workspaces/{workspaceId}/sync";
    }

    private static object UpdateOperation(Guid operationId, Guid workspaceId)
    {
        return new
        {
            operations = new[]
            {
                new
                {
                    operationId,
                    entityType = "workspace",
                    entityId = workspaceId,
                    kind = "Update",
                    payload = new { name = "Changed by sync" },
                },
            },
        };
    }
}
