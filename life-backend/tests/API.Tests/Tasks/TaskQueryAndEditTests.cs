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
public class TaskQueryAndEditTests(ApiFactory api)
{
    private const uint _version = 41;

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

    private Guid AddTask(
        Guid workspaceId,
        string title = "Buy milk",
        TaskItemStatus status = TaskItemStatus.Todo,
        Guid? parentTaskId = null)
    {
        var task = new TaskItem
        {
            Title = title,
            Status = status,
            WorkspaceId = workspaceId,
            AuthorId = _memberId,
            ParentTaskId = parentTaskId,
            RowVersion = _version,
        };
        _tasks.Add(task);

        return task.Id;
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

    private static string Route(Guid workspaceId, Guid? taskId = null)
    {
        var route = $"/api/v1/workspaces/{workspaceId}/tasks";

        return taskId is null ? route : $"{route}/{taskId}";
    }

    private static object Edit(string title = "Buy bread", uint version = _version)
    {
        return new { title, description = "Two loaves", priority = "High", rowVersion = RowVersionToken.Format(version) };
    }

    [Fact]
    public async Task Get_WithoutFilters_Returns200WithThePageOfTheWorkspaceOnly()
    {
        var workspaceId = AddWorkspace();
        var otherWorkspaceId = AddWorkspace();
        AddTask(workspaceId);
        AddTask(workspaceId, "Call Ana");
        AddTask(otherWorkspaceId, "Foreign");
        var client = CreateClient(_memberId);

        var response = await client.GetAsync(Route(workspaceId));

        var page = await response.Content.ReadFromJsonAsync<TaskPage>();
        Assert.Equal((HttpStatusCode.OK, 2, 1), (response.StatusCode, page?.TotalCount, page?.Page));
    }

    [Fact]
    public async Task Get_WithStatusFilterAndPageSize_ReturnsTheRequestedSlice()
    {
        var workspaceId = AddWorkspace();
        AddTask(workspaceId, "A", TaskItemStatus.Done);
        AddTask(workspaceId, "B", TaskItemStatus.Done);
        AddTask(workspaceId, "C", TaskItemStatus.Todo);
        var client = CreateClient(_memberId);

        var response = await client.GetAsync($"{Route(workspaceId)}?status=Done&page=2&pageSize=1");

        var page = await response.Content.ReadFromJsonAsync<TaskPage>();
        Assert.Equal((HttpStatusCode.OK, 2, 1), (response.StatusCode, page?.TotalCount, page?.Items.Count));
    }

    [Fact]
    public async Task Get_WithAPageSizeOverTheLimit_Returns400WithThePageSizeField()
    {
        var workspaceId = AddWorkspace();
        var client = CreateClient(_memberId);

        var response = await client.GetAsync($"{Route(workspaceId)}?pageSize={ListTasksRequestValidator.MaxPageSize + 1}");

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(
            (HttpStatusCode.BadRequest, true),
            (response.StatusCode, document.RootElement.GetProperty("errors").TryGetProperty("PageSize", out _)));
    }

    [Fact]
    public async Task Get_AsANonMember_Returns404()
    {
        var workspaceId = AddWorkspace();
        var client = CreateClient(_strangerId);

        var response = await client.GetAsync(Route(workspaceId));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Get_WithoutSession_Returns401()
    {
        var workspaceId = AddWorkspace();
        var client = CreateClient(null);

        var response = await client.GetAsync(Route(workspaceId));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task GetById_WithATaskOfTheWorkspace_Returns200WithTheTask()
    {
        var workspaceId = AddWorkspace();
        var taskId = AddTask(workspaceId);
        var client = CreateClient(_memberId);

        var response = await client.GetAsync(Route(workspaceId, taskId));

        var task = await response.Content.ReadFromJsonAsync<TaskResponse>();
        Assert.Equal(
            (HttpStatusCode.OK, taskId, RowVersionToken.Format(_version)),
            (response.StatusCode, task?.Id, task?.RowVersion));
    }

    [Fact]
    public async Task GetById_WithATaskOfAnotherWorkspace_Returns404()
    {
        var workspaceId = AddWorkspace();
        var otherTaskId = AddTask(AddWorkspace());
        var client = CreateClient(_memberId);

        var response = await client.GetAsync(Route(workspaceId, otherTaskId));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Put_WithTheCurrentVersion_Returns200AndStoresTheChangeWithTheEditor()
    {
        var workspaceId = AddWorkspace();
        var taskId = AddTask(workspaceId);
        var client = CreateClient(_memberId);

        var response = await client.PutAsJsonAsync(Route(workspaceId, taskId), Edit());

        var stored = _tasks.Tasks.Single();
        Assert.Equal(
            (HttpStatusCode.OK, "Buy bread", TaskItemPriority.High, _memberId),
            (response.StatusCode, stored.Title, stored.Priority, stored.UpdatedById));
    }

    [Fact]
    public async Task Put_WithAStaleVersion_Returns409AndKeepsTheData()
    {
        var workspaceId = AddWorkspace();
        var taskId = AddTask(workspaceId);
        var client = CreateClient(_memberId);

        var response = await client.PutAsJsonAsync(Route(workspaceId, taskId), Edit(version: _version - 1));

        Assert.Equal((HttpStatusCode.Conflict, "Buy milk"), (response.StatusCode, _tasks.Tasks.Single().Title));
    }

    [Fact]
    public async Task Put_WithATaskOfAnotherWorkspace_Returns404AndKeepsTheData()
    {
        var workspaceId = AddWorkspace();
        var otherTaskId = AddTask(AddWorkspace());
        var client = CreateClient(_memberId);

        var response = await client.PutAsJsonAsync(Route(workspaceId, otherTaskId), Edit());

        Assert.Equal((HttpStatusCode.NotFound, "Buy milk"), (response.StatusCode, _tasks.Tasks.Single().Title));
    }

    [Fact]
    public async Task Put_InAnArchivedWorkspace_Returns409AndKeepsTheData()
    {
        var workspaceId = AddWorkspace(WorkspaceStatus.Archived);
        var taskId = AddTask(workspaceId);
        var client = CreateClient(_memberId);

        var response = await client.PutAsJsonAsync(Route(workspaceId, taskId), Edit());

        Assert.Equal((HttpStatusCode.Conflict, "Buy milk"), (response.StatusCode, _tasks.Tasks.Single().Title));
    }

    [Fact]
    public async Task Put_WithoutTitle_Returns400WithTheTitleField()
    {
        var workspaceId = AddWorkspace();
        var taskId = AddTask(workspaceId);
        var client = CreateClient(_memberId);

        var response = await client.PutAsJsonAsync(Route(workspaceId, taskId), Edit(title: ""));

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(
            (HttpStatusCode.BadRequest, true),
            (response.StatusCode, document.RootElement.GetProperty("errors").TryGetProperty("Title", out _)));
    }

    [Fact]
    public async Task Put_WithoutSession_Returns401()
    {
        var workspaceId = AddWorkspace();
        var taskId = AddTask(workspaceId);
        var client = CreateClient(null);

        var response = await client.PutAsJsonAsync(Route(workspaceId, taskId), Edit());

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Delete_WithATaskOfTheWorkspace_Returns204AndMarksItDeletedByTheUser()
    {
        var workspaceId = AddWorkspace();
        var taskId = AddTask(workspaceId);
        var client = CreateClient(_memberId);

        var response = await client.DeleteAsync(Route(workspaceId, taskId));

        var stored = _tasks.Tasks.Single();
        Assert.Equal(
            (HttpStatusCode.NoContent, true, _memberId),
            (response.StatusCode, stored.IsDeleted, stored.DeletedById));
    }

    [Fact]
    public async Task Delete_ThenGet_Returns404()
    {
        var workspaceId = AddWorkspace();
        var taskId = AddTask(workspaceId);
        var client = CreateClient(_memberId);
        await client.DeleteAsync(Route(workspaceId, taskId));

        var response = await client.GetAsync(Route(workspaceId, taskId));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Delete_WithATaskOfAnotherWorkspace_Returns404AndKeepsIt()
    {
        var workspaceId = AddWorkspace();
        var otherTaskId = AddTask(AddWorkspace());
        var client = CreateClient(_memberId);

        var response = await client.DeleteAsync(Route(workspaceId, otherTaskId));

        Assert.Equal((HttpStatusCode.NotFound, false), (response.StatusCode, _tasks.Tasks.Single().IsDeleted));
    }

    [Fact]
    public async Task Delete_InAnArchivedWorkspace_Returns409AndKeepsIt()
    {
        var workspaceId = AddWorkspace(WorkspaceStatus.Archived);
        var taskId = AddTask(workspaceId);
        var client = CreateClient(_memberId);

        var response = await client.DeleteAsync(Route(workspaceId, taskId));

        Assert.Equal((HttpStatusCode.Conflict, false), (response.StatusCode, _tasks.Tasks.Single().IsDeleted));
    }

    [Fact]
    public async Task Delete_WithSubtasks_Returns409AndKeepsIt()
    {
        var workspaceId = AddWorkspace();
        var parentId = AddTask(workspaceId);
        AddTask(workspaceId, "Child", parentTaskId: parentId);
        var client = CreateClient(_memberId);

        var response = await client.DeleteAsync(Route(workspaceId, parentId));

        Assert.Equal(
            (HttpStatusCode.Conflict, 0),
            (response.StatusCode, _tasks.Tasks.Count(task => task.IsDeleted)));
    }
}
