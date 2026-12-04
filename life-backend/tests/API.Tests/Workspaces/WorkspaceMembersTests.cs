using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Life.API.Tests.Support;
using Life.Application.Audit;
using Life.Application.Common;
using Life.Application.Workspaces;
using Life.Domain.Workspaces;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Life.API.Tests.Workspaces;

[Collection(ApiCollection.Name)]
public class WorkspaceMembersTests(ApiFactory api)
{
    private readonly Guid _ownerId = Guid.NewGuid();

    private readonly Guid _adminId = Guid.NewGuid();

    private readonly Guid _memberId = Guid.NewGuid();

    private readonly Guid _strangerId = Guid.NewGuid();

    private readonly InMemoryWorkspaceRepository _workspaces = new();

    private Guid AddWorkspace()
    {
        var workspace = new Workspace
        {
            Name = "Home",
            OwnerId = _ownerId,
            Members =
            [
                new WorkspaceMember { UserId = _ownerId, Role = WorkspaceRole.Owner },
                new WorkspaceMember { UserId = _adminId, Role = WorkspaceRole.Admin },
                new WorkspaceMember { UserId = _memberId, Role = WorkspaceRole.Member },
            ],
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
                memberships.Add(workspace.Id, member.UserId, $"Person {member.Role}", member.Role);
            }
        }

        var factory = api.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<IWorkspaceRepository>(_workspaces);
            services.AddSingleton<IWorkspaceMemberRepository>(new InMemoryWorkspaceMemberRepository(_workspaces));
            services.AddSingleton<IWorkspaceMembershipReader>(memberships);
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

    private static string MembersRoute(Guid workspaceId)
    {
        return $"/api/v1/Workspaces/{workspaceId}/members";
    }

    private WorkspaceRole RoleOf(Guid workspaceId, Guid userId)
    {
        return _workspaces.Workspaces.Single(workspace => workspace.Id == workspaceId)
            .Members.Single(member => member.UserId == userId).Role;
    }

    [Fact]
    public async Task Get_Members_AsAMember_ReturnsEveryMemberWithTheirRole()
    {
        var id = AddWorkspace();
        var client = CreateClient(_memberId);

        var response = await client.GetAsync(MembersRoute(id));

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var roles = document.RootElement.EnumerateArray()
            .Select(member => member.GetProperty("role").GetString())
            .Order();
        Assert.Equal(
            (HttpStatusCode.OK, "Admin,Member,Owner"),
            (response.StatusCode, string.Join(',', roles)));
    }

    [Fact]
    public async Task Get_Members_AsANonMember_Returns404()
    {
        var id = AddWorkspace();
        var client = CreateClient(_strangerId);

        var response = await client.GetAsync(MembersRoute(id));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Get_Members_WithoutSession_Returns401()
    {
        var id = AddWorkspace();
        var client = CreateClient(userId: null);

        var response = await client.GetAsync(MembersRoute(id));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Put_Role_AsTheOwner_ChangesTheRole()
    {
        var id = AddWorkspace();
        var client = CreateClient(_ownerId);

        var response = await client.PutAsJsonAsync($"{MembersRoute(id)}/{_memberId}", new { role = "Admin" });

        Assert.Equal(
            (HttpStatusCode.NoContent, WorkspaceRole.Admin),
            (response.StatusCode, RoleOf(id, _memberId)));
    }

    [Fact]
    public async Task Put_Role_AsAMember_Returns403()
    {
        var id = AddWorkspace();
        var client = CreateClient(_memberId);

        var response = await client.PutAsJsonAsync($"{MembersRoute(id)}/{_adminId}", new { role = "Member" });

        Assert.Equal(
            (HttpStatusCode.Forbidden, WorkspaceRole.Admin),
            (response.StatusCode, RoleOf(id, _adminId)));
    }

    [Fact]
    public async Task Put_Role_AsAnAdminRaisingSomeoneToAdmin_Returns403()
    {
        var id = AddWorkspace();
        var client = CreateClient(_adminId);

        var response = await client.PutAsJsonAsync($"{MembersRoute(id)}/{_memberId}", new { role = "Admin" });

        Assert.Equal(
            (HttpStatusCode.Forbidden, WorkspaceRole.Member),
            (response.StatusCode, RoleOf(id, _memberId)));
    }

    [Fact]
    public async Task Put_Role_OnTheOwner_IsRejectedAndKeepsTheOwner()
    {
        var id = AddWorkspace();
        var client = CreateClient(_adminId);

        var response = await client.PutAsJsonAsync($"{MembersRoute(id)}/{_ownerId}", new { role = "Member" });

        Assert.Equal(
            (HttpStatusCode.Conflict, WorkspaceRole.Owner),
            (response.StatusCode, RoleOf(id, _ownerId)));
    }

    [Fact]
    public async Task Put_Role_WithOwnerAsTheNewRole_Returns400()
    {
        var id = AddWorkspace();
        var client = CreateClient(_ownerId);

        var response = await client.PutAsJsonAsync($"{MembersRoute(id)}/{_memberId}", new { role = "Owner" });

        Assert.Equal(
            (HttpStatusCode.BadRequest, WorkspaceRole.Member),
            (response.StatusCode, RoleOf(id, _memberId)));
    }

    [Fact]
    public async Task Put_Role_OnAnUnknownMember_Returns404()
    {
        var id = AddWorkspace();
        var client = CreateClient(_ownerId);

        var response = await client.PutAsJsonAsync($"{MembersRoute(id)}/{_strangerId}", new { role = "Admin" });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Delete_Member_AsTheOwner_RemovesTheMember()
    {
        var id = AddWorkspace();
        var client = CreateClient(_ownerId);

        var response = await client.DeleteAsync($"{MembersRoute(id)}/{_adminId}");

        Assert.Equal(
            (HttpStatusCode.NoContent, 2),
            (response.StatusCode, _workspaces.Workspaces.Single().Members.Count));
    }

    [Fact]
    public async Task Delete_Member_AsAMember_Returns403()
    {
        var id = AddWorkspace();
        var client = CreateClient(_memberId);

        var response = await client.DeleteAsync($"{MembersRoute(id)}/{_adminId}");

        Assert.Equal(
            (HttpStatusCode.Forbidden, 3),
            (response.StatusCode, _workspaces.Workspaces.Single().Members.Count));
    }

    [Fact]
    public async Task Delete_Member_OnTheOwner_IsRejectedAndKeepsTheOwner()
    {
        var id = AddWorkspace();
        var client = CreateClient(_adminId);

        var response = await client.DeleteAsync($"{MembersRoute(id)}/{_ownerId}");

        Assert.Equal(
            (HttpStatusCode.Conflict, 3),
            (response.StatusCode, _workspaces.Workspaces.Single().Members.Count));
    }

    [Fact]
    public async Task Delete_Member_AsANonMember_Returns404()
    {
        var id = AddWorkspace();
        var client = CreateClient(_strangerId);

        var response = await client.DeleteAsync($"{MembersRoute(id)}/{_memberId}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
