using System.Net.Http.Json;
using Life.Application.Workspaces;
using Life.Domain.Workspaces;
using Microsoft.EntityFrameworkCore;

namespace Life.API.Tests.Support;

public static class TestWorkspaces
{
    public const string Route = "/api/v1/Workspaces";

    public static async Task<Guid> CreateAsync(TestAccount owner, string name)
    {
        var response = await owner.Client.PostAsJsonAsync(Route, new { name, type = "Household" });
        response.EnsureSuccessStatusCode();

        return (await response.Content.ReadFromJsonAsync<CreateWorkspaceResponse>())!.Id;
    }

    public static async Task<WorkspaceSummaryResponse> GetAsync(TestAccount account, Guid workspaceId)
    {
        var response = await account.Client.GetAsync($"{Route}/{workspaceId}");
        response.EnsureSuccessStatusCode();

        return (await response.Content.ReadFromJsonAsync<WorkspaceSummaryResponse>())!;
    }

    public static async Task AddMemberAsync(
        DatabaseApiFactory api,
        Guid workspaceId,
        Guid userId,
        WorkspaceRole role)
    {
        await using var context = api.CreateContext();
        context.WorkspaceMembers.Add(new WorkspaceMember
        {
            WorkspaceId = workspaceId,
            UserId = userId,
            Role = role,
        });
        await context.SaveChangesAsync();
    }

    public static async Task<(string Name, WorkspaceStatus Status)> ReadAsync(
        DatabaseApiFactory api,
        Guid workspaceId)
    {
        await using var context = api.CreateContext();
        var workspace = await context.Workspaces
            .AsNoTracking()
            .SingleAsync(candidate => candidate.Id == workspaceId);

        return (workspace.Name, workspace.Status);
    }
}
