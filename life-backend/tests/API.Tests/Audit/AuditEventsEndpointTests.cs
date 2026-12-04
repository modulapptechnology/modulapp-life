using System.Net;
using System.Text.Json;
using Life.API.Tests.Support;
using Life.Application.Audit;
using Life.Application.Common;
using Life.Application.Workspaces;
using Life.Domain.Audit;
using Life.Domain.Workspaces;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Life.API.Tests.Audit;

[Collection(ApiCollection.Name)]
public class AuditEventsEndpointTests(ApiFactory api)
{
    private readonly Guid _workspaceId = Guid.NewGuid();

    private readonly Guid _ownerId = Guid.NewGuid();

    private readonly Guid _adminId = Guid.NewGuid();

    private readonly Guid _memberId = Guid.NewGuid();

    private readonly Guid _strangerId = Guid.NewGuid();

    private readonly RecordingAuditLog _audit = new();

    private string Route => $"/api/v1/workspaces/{_workspaceId}/audit-events";

    private HttpClient CreateClient(Guid? userId)
    {
        var memberships = new InMemoryWorkspaceMembershipReader();
        memberships.Add(_workspaceId, _ownerId, "Owner person", WorkspaceRole.Owner);
        memberships.Add(_workspaceId, _adminId, "Admin person", WorkspaceRole.Admin);
        memberships.Add(_workspaceId, _memberId, "Member person", WorkspaceRole.Member);

        var factory = api.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<IWorkspaceMembershipReader>(memberships);
            services.AddSingleton<IAuditEventRepository>(new StubAuditEventRepository(_workspaceId));
            services.AddSingleton<IAuditLog>(_audit);
            services.AddSingleton<IUnitOfWork, PassThroughUnitOfWork>();
        }));
        var client = factory.CreateClient();

        if (userId is not null)
        {
            client.DefaultRequestHeaders.Add(TestAuthentication.Header, userId.Value.ToString());
        }

        return client;
    }

    [Fact]
    public async Task Get_AsAnAdmin_Returns200WithThePageOfEvents()
    {
        var client = CreateClient(_adminId);

        var response = await client.GetAsync(Route);

        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(
            (HttpStatusCode.OK, 1),
            (response.StatusCode, body.RootElement.GetProperty("totalCount").GetInt32()));
    }

    [Fact]
    public async Task Get_AsTheOwner_Returns200()
    {
        var client = CreateClient(_ownerId);

        var response = await client.GetAsync(Route);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Get_WithoutToken_Returns401()
    {
        var client = CreateClient(userId: null);

        var response = await client.GetAsync(Route);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Get_AsAMember_Returns403()
    {
        var client = CreateClient(_memberId);

        var response = await client.GetAsync(Route);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Get_AsAMember_RecordsTheDeniedAccess()
    {
        var client = CreateClient(_memberId);

        await client.GetAsync(Route);

        var entry = Assert.Single(_audit.Entries);
        Assert.Equal(
            new AuditEntry(
                AuditAction.AccessDenied,
                AuditResourceType.Workspace,
                _workspaceId,
                _memberId,
                _workspaceId,
                AuditOutcome.Denied),
            entry);
    }

    [Fact]
    public async Task Get_AsAStranger_Returns404WithoutRecordingAnything()
    {
        var client = CreateClient(_strangerId);

        var response = await client.GetAsync(Route);

        Assert.Equal((HttpStatusCode.NotFound, 0), (response.StatusCode, _audit.Entries.Count));
    }

    [Fact]
    public async Task Get_WithAPageSizeOverTheLimit_Returns400()
    {
        var client = CreateClient(_adminId);

        var response = await client.GetAsync($"{Route}?pageSize={ListAuditEventsRequestValidator.MaxPageSize + 1}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData("POST")]
    [InlineData("PUT")]
    [InlineData("PATCH")]
    [InlineData("DELETE")]
    public async Task Send_AnyMethodThatWouldChangeEventsToTheCollection_Returns405(string method)
    {
        var client = CreateClient(_adminId);
        var request = new HttpRequestMessage(new HttpMethod(method), Route);

        var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.MethodNotAllowed, response.StatusCode);
    }

    [Theory]
    [InlineData("PUT")]
    [InlineData("PATCH")]
    [InlineData("DELETE")]
    public async Task Send_AnyMethodThatWouldChangeASingleEvent_Returns404BecauseTheRouteDoesNotExist(string method)
    {
        var client = CreateClient(_adminId);
        var request = new HttpRequestMessage(new HttpMethod(method), $"{Route}/{Guid.NewGuid()}");

        var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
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

    private sealed class StubAuditEventRepository(Guid workspaceId) : IAuditEventRepository
    {
        public Task<AuditEventPage> ListAsync(
            Guid requestedWorkspaceId,
            ListAuditEventsRequest request,
            CancellationToken cancellationToken = default)
        {
            var item = new AuditEventResponse(
                Guid.NewGuid(),
                new DateTime(2026, 12, 4, 15, 0, 0, DateTimeKind.Utc),
                null,
                AuditAction.TaskDeleted,
                AuditResourceType.Task,
                Guid.NewGuid(),
                workspaceId,
                AuditOutcome.Succeeded,
                "corr-1");
            IReadOnlyList<AuditEventResponse> items = requestedWorkspaceId == workspaceId ? [item] : [];

            return Task.FromResult(new AuditEventPage(items, 1, ListAuditEventsRequestValidator.DefaultPageSize, items.Count));
        }
    }
}
