using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Life.API.Tests.Support;
using Life.Application.Audit;
using Life.Application.Common;
using Life.Application.Tasks;
using Life.Application.Workspaces;
using Life.Domain.Tasks;
using Life.Domain.Workspaces;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Life.API.Tests.Tasks;

[Collection(ApiCollection.Name)]
public class CreateTaskTests(ApiFactory api)
{
    private readonly Guid _memberId = Guid.NewGuid();

    private readonly Guid _strangerId = Guid.NewGuid();

    private readonly InMemoryWorkspaceRepository _workspaces = new();

    private readonly InMemoryTaskRepository _tasks = new();

    private Guid AddWorkspace(WorkspaceStatus status = WorkspaceStatus.Active)
    {
        var workspace = new Workspace
        {
            Name = "Home",
            Status = status,
            OwnerId = _memberId,
            Members = [new WorkspaceMember { UserId = _memberId, Role = WorkspaceRole.Member }],
        };
        _workspaces.Add(workspace);

        return workspace.Id;
    }

    private HttpClient CreateClient(Guid? userId)
    {
        var memberships = new InMemoryWorkspaceMembershipReader();

        foreach (var workspace in _workspaces.Workspaces)
        {
            foreach (var member in workspace.Members)
            {
                memberships.Add(workspace.Id, member.UserId, "Person", member.Role);
            }
        }

        var factory = api.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<IWorkspaceRepository>(_workspaces);
            services.AddSingleton<IWorkspaceMembershipReader>(memberships);
            services.AddSingleton<ITaskRepository>(_tasks);
            services.AddSingleton<IUnitOfWork, PassThroughUnitOfWork>();
            services.AddSingleton<IAuditLog, NullAuditLog>();
        }));
        var client = factory.CreateClient();

        if (userId is not null)
        {
            client.DefaultRequestHeaders.Add(TestAuthentication.Header, userId.Value.ToString());
        }

        return client;
    }

    private static string Route(Guid workspaceId)
    {
        return $"/api/v1/workspaces/{workspaceId}/tasks";
    }

    [Fact]
    public async Task Post_WithValidData_Returns201WithTheIdOfTheNewTask()
    {
        var workspaceId = AddWorkspace();
        var client = CreateClient(_memberId);

        var response = await client.PostAsJsonAsync(
            Route(workspaceId),
            new { title = "Buy milk", description = "Two liters", priority = "High" });

        var body = await response.Content.ReadFromJsonAsync<CreateTaskResponse>();
        Assert.Equal(
            (HttpStatusCode.Created, _tasks.Tasks.Single().Id),
            (response.StatusCode, body?.Id));
    }

    [Fact]
    public async Task Post_WithValidData_StoresTheTaskAsTodoInTheWorkspaceWithTheAuthor()
    {
        var workspaceId = AddWorkspace();
        var client = CreateClient(_memberId);

        await client.PostAsJsonAsync(Route(workspaceId), new { title = "Buy milk" });

        var stored = _tasks.Tasks.Single();
        Assert.Equal(
            (TaskItemStatus.Todo, TaskItemPriority.Medium, workspaceId, _memberId),
            (stored.Status, stored.Priority, stored.WorkspaceId, stored.AuthorId));
    }

    [Fact]
    public async Task Post_WithoutSession_Returns401()
    {
        var workspaceId = AddWorkspace();
        var client = CreateClient(null);

        var response = await client.PostAsJsonAsync(Route(workspaceId), new { title = "Buy milk" });

        Assert.Equal((HttpStatusCode.Unauthorized, 0), (response.StatusCode, _tasks.Tasks.Count));
    }

    [Fact]
    public async Task Post_WithoutTitle_Returns400WithTheTitleField()
    {
        var workspaceId = AddWorkspace();
        var client = CreateClient(_memberId);

        var response = await client.PostAsJsonAsync(Route(workspaceId), new { title = "" });

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(
            (HttpStatusCode.BadRequest, true, 0),
            (
                response.StatusCode,
                document.RootElement.GetProperty("errors").TryGetProperty("Title", out _),
                _tasks.Tasks.Count));
    }

    [Fact]
    public async Task Post_WithDueDateBeforeThePlannedDate_Returns400WithTheDueDateField()
    {
        var workspaceId = AddWorkspace();
        var client = CreateClient(_memberId);

        var response = await client.PostAsJsonAsync(
            Route(workspaceId),
            new { title = "Buy milk", plannedAt = "2026-12-02T08:00:00Z", dueAt = "2026-12-01T08:00:00Z" });

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(
            (HttpStatusCode.BadRequest, true, 0),
            (
                response.StatusCode,
                document.RootElement.GetProperty("errors").TryGetProperty("DueAt", out _),
                _tasks.Tasks.Count));
    }

    [Fact]
    public async Task Post_WithUnknownPriority_Returns400()
    {
        var workspaceId = AddWorkspace();
        var client = CreateClient(_memberId);

        var response = await client.PostAsJsonAsync(
            Route(workspaceId),
            new { title = "Buy milk", priority = "Critical" });

        Assert.Equal((HttpStatusCode.BadRequest, 0), (response.StatusCode, _tasks.Tasks.Count));
    }

    [Fact]
    public async Task Post_AsAUserOutsideTheWorkspace_Returns404AndStoresNothing()
    {
        var workspaceId = AddWorkspace();
        var client = CreateClient(_strangerId);

        var response = await client.PostAsJsonAsync(Route(workspaceId), new { title = "Buy milk" });

        Assert.Equal((HttpStatusCode.NotFound, 0), (response.StatusCode, _tasks.Tasks.Count));
    }

    [Fact]
    public async Task Post_WhenTheWorkspaceIsArchived_Returns409AndStoresNothing()
    {
        var workspaceId = AddWorkspace(WorkspaceStatus.Archived);
        var client = CreateClient(_memberId);

        var response = await client.PostAsJsonAsync(Route(workspaceId), new { title = "Buy milk" });

        Assert.Equal((HttpStatusCode.Conflict, 0), (response.StatusCode, _tasks.Tasks.Count));
    }
}
