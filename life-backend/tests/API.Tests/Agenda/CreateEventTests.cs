using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Life.API.Tests.Support;
using Life.Application.Agenda;
using Life.Application.Audit;
using Life.Application.Common;
using Life.Application.Workspaces;
using Life.Domain.Audit;
using Life.Domain.Workspaces;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Life.API.Tests.Agenda;

[Collection(ApiCollection.Name)]
public class CreateEventTests(ApiFactory api)
{
    private readonly Guid _memberId = Guid.NewGuid();

    private readonly Guid _strangerId = Guid.NewGuid();

    private readonly InMemoryWorkspaceRepository _workspaces = new();

    private readonly InMemoryEventRepository _events = new();

    private readonly RecordingAuditLog _audit = new();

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
            services.AddSingleton<IEventRepository>(_events);
            services.AddSingleton<IUnitOfWork, PassThroughUnitOfWork>();
            services.AddSingleton<IAuditLog>(_audit);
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
        return $"/api/v1/workspaces/{workspaceId}/events";
    }

    private static object ValidBody()
    {
        return new
        {
            title = "Planning",
            description = "Quarterly review",
            startAt = "2026-12-01T08:00:00Z",
            endAt = "2026-12-01T09:00:00Z",
            timeZone = "America/Bogota",
        };
    }

    private static async Task<bool> HasErrorForAsync(HttpResponseMessage response, string field)
    {
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());

        return document.RootElement.GetProperty("errors").TryGetProperty(field, out _);
    }

    [Fact]
    public async Task Post_WithValidData_Returns201WithTheIdOfTheNewEvent()
    {
        var workspaceId = AddWorkspace();
        var client = CreateClient(_memberId);

        var response = await client.PostAsJsonAsync(Route(workspaceId), ValidBody());

        var body = await response.Content.ReadFromJsonAsync<CreateEventResponse>();
        Assert.Equal(
            (HttpStatusCode.Created, _events.Events.Single().Id),
            (response.StatusCode, body?.Id));
    }

    [Fact]
    public async Task Post_WithValidData_StoresTheEventInTheWorkspaceWithTheAuthorAndTheTimeZone()
    {
        var workspaceId = AddWorkspace();
        var client = CreateClient(_memberId);

        await client.PostAsJsonAsync(Route(workspaceId), ValidBody());

        var stored = _events.Events.Single();
        Assert.Equal(
            ("Planning", "America/Bogota", workspaceId, _memberId, new DateTime(2026, 12, 1, 8, 0, 0, DateTimeKind.Utc)),
            (stored.Title, stored.TimeZone, stored.WorkspaceId, stored.AuthorId, stored.StartAt));
    }

    [Fact]
    public async Task Post_WithValidData_RecordsTheCreationInTheAudit()
    {
        var workspaceId = AddWorkspace();
        var client = CreateClient(_memberId);

        await client.PostAsJsonAsync(Route(workspaceId), ValidBody());

        Assert.Equal(
            new AuditEntry(
                AuditAction.EventCreated,
                AuditResourceType.Event,
                _events.Events.Single().Id,
                _memberId,
                workspaceId,
                AuditOutcome.Succeeded),
            Assert.Single(_audit.Entries));
    }

    [Fact]
    public async Task Post_WithoutSession_Returns401()
    {
        var workspaceId = AddWorkspace();
        var client = CreateClient(null);

        var response = await client.PostAsJsonAsync(Route(workspaceId), ValidBody());

        Assert.Equal((HttpStatusCode.Unauthorized, 0), (response.StatusCode, _events.Events.Count));
    }

    [Fact]
    public async Task Post_WithoutTitle_Returns400WithTheTitleField()
    {
        var workspaceId = AddWorkspace();
        var client = CreateClient(_memberId);

        var response = await client.PostAsJsonAsync(
            Route(workspaceId),
            new { title = "", startAt = "2026-12-01T08:00:00Z", endAt = "2026-12-01T09:00:00Z" });

        Assert.Equal(
            (HttpStatusCode.BadRequest, true, 0),
            (response.StatusCode, await HasErrorForAsync(response, "Title"), _events.Events.Count));
    }

    [Fact]
    public async Task Post_WithEndBeforeTheStart_Returns400WithTheEndAtField()
    {
        var workspaceId = AddWorkspace();
        var client = CreateClient(_memberId);

        var response = await client.PostAsJsonAsync(
            Route(workspaceId),
            new { title = "Planning", startAt = "2026-12-01T09:00:00Z", endAt = "2026-12-01T08:00:00Z" });

        Assert.Equal(
            (HttpStatusCode.BadRequest, true, 0),
            (response.StatusCode, await HasErrorForAsync(response, "EndAt"), _events.Events.Count));
    }

    [Fact]
    public async Task Post_WithoutDates_Returns400WithBothDateFields()
    {
        var workspaceId = AddWorkspace();
        var client = CreateClient(_memberId);

        var response = await client.PostAsJsonAsync(Route(workspaceId), new { title = "Planning" });

        Assert.Equal(
            (HttpStatusCode.BadRequest, true, true),
            (response.StatusCode, await HasErrorForAsync(response, "StartAt"), await HasErrorForAsync(response, "EndAt")));
    }

    [Fact]
    public async Task Post_WithUnknownTimeZone_Returns400WithTheTimeZoneField()
    {
        var workspaceId = AddWorkspace();
        var client = CreateClient(_memberId);

        var response = await client.PostAsJsonAsync(
            Route(workspaceId),
            new
            {
                title = "Planning",
                startAt = "2026-12-01T08:00:00Z",
                endAt = "2026-12-01T09:00:00Z",
                timeZone = "Mars/Olympus",
            });

        Assert.Equal(
            (HttpStatusCode.BadRequest, true, 0),
            (response.StatusCode, await HasErrorForAsync(response, "TimeZone"), _events.Events.Count));
    }

    [Fact]
    public async Task Post_AsAUserOutsideTheWorkspace_Returns404AndStoresNothing()
    {
        var workspaceId = AddWorkspace();
        var client = CreateClient(_strangerId);

        var response = await client.PostAsJsonAsync(Route(workspaceId), ValidBody());

        Assert.Equal((HttpStatusCode.NotFound, 0), (response.StatusCode, _events.Events.Count));
    }

    [Fact]
    public async Task Post_WhenTheWorkspaceIsArchived_Returns409AndStoresNothing()
    {
        var workspaceId = AddWorkspace(WorkspaceStatus.Archived);
        var client = CreateClient(_memberId);

        var response = await client.PostAsJsonAsync(Route(workspaceId), ValidBody());

        Assert.Equal((HttpStatusCode.Conflict, 0), (response.StatusCode, _events.Events.Count));
    }

    private sealed class RecordingAuditLog : IAuditLog
    {
        private readonly List<AuditEntry> _entries = [];

        public IReadOnlyList<AuditEntry> Entries => _entries;

        public void Record(AuditEntry entry)
        {
            _entries.Add(entry);
        }
    }
}
