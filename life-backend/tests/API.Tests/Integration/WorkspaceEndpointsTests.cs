using System.Net;
using System.Net.Http.Json;
using Life.API.Tests.Support;
using Life.Application.Workspaces;
using Life.Domain.Workspaces;
using Life.Support;
using Microsoft.EntityFrameworkCore;

namespace Life.API.Tests.Integration;

[Collection(DatabaseApiCollection.Name)]
public class WorkspaceEndpointsTests(DatabaseApiFactory api)
{
    [RequiresTestDatabaseFact]
    public async Task Create_WithValidData_Returns201AndStoresTheCreatorAsOwner()
    {
        var owner = await TestAccount.SignUpAsync(api);

        var response = await owner.Client.PostAsJsonAsync(
            TestWorkspaces.Route,
            new { name = "Home", type = "Household" });

        var body = await response.Content.ReadFromJsonAsync<CreateWorkspaceResponse>();
        await using var context = api.CreateContext();
        var member = await context.WorkspaceMembers
            .AsNoTracking()
            .SingleAsync(candidate => candidate.WorkspaceId == body!.Id);
        Assert.Equal(
            (HttpStatusCode.Created, owner.Id, WorkspaceRole.Owner),
            (response.StatusCode, member.UserId, member.Role));
    }

    [RequiresTestDatabaseFact]
    public async Task Create_WithoutName_Returns400AndStoresNothing()
    {
        var owner = await TestAccount.SignUpAsync(api);

        var response = await owner.Client.PostAsJsonAsync(
            TestWorkspaces.Route,
            new { name = string.Empty, type = "Household" });

        await using var context = api.CreateContext();
        Assert.Equal(
            (HttpStatusCode.BadRequest, 0),
            (
                response.StatusCode,
                await context.Workspaces.CountAsync(workspace => workspace.OwnerId == owner.Id)));
    }

    [RequiresTestDatabaseFact]
    public async Task List_AsAMember_Returns200WithOnlyTheOwnWorkspaces()
    {
        var owner = await TestAccount.SignUpAsync(api);
        var other = await TestAccount.SignUpAsync(api);
        var ownId = await TestWorkspaces.CreateAsync(owner, "Own");
        await TestWorkspaces.CreateAsync(other, "Foreign");

        var response = await owner.Client.GetAsync(TestWorkspaces.Route);

        var body = await response.Content.ReadFromJsonAsync<List<WorkspaceSummaryResponse>>();
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(ownId, Assert.Single(body!).Id);
    }

    [RequiresTestDatabaseFact]
    public async Task Get_AsTheOwner_Returns200WithTheWorkspaceData()
    {
        var owner = await TestAccount.SignUpAsync(api);
        var id = await TestWorkspaces.CreateAsync(owner, "Home");

        var response = await owner.Client.GetAsync($"{TestWorkspaces.Route}/{id}");

        var body = await response.Content.ReadFromJsonAsync<WorkspaceSummaryResponse>();
        Assert.Equal(
            (HttpStatusCode.OK, id, "Home", WorkspaceRole.Owner, false),
            (response.StatusCode, body!.Id, body.Name, body.Role, string.IsNullOrEmpty(body.RowVersion)));
    }

    [RequiresTestDatabaseFact]
    public async Task Get_ANonExistentWorkspace_Returns404()
    {
        var owner = await TestAccount.SignUpAsync(api);

        var response = await owner.Client.GetAsync($"{TestWorkspaces.Route}/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [RequiresTestDatabaseFact]
    public async Task Update_AsTheOwner_Returns200AndStoresTheNewName()
    {
        var owner = await TestAccount.SignUpAsync(api);
        var id = await TestWorkspaces.CreateAsync(owner, "Home");
        var current = await TestWorkspaces.GetAsync(owner, id);

        var response = await UpdateAsync(owner, id, "Renamed", current.RowVersion);

        Assert.Equal(
            (HttpStatusCode.OK, "Renamed"),
            (response.StatusCode, (await TestWorkspaces.ReadAsync(api, id)).Name));
    }

    [RequiresTestDatabaseFact]
    public async Task Update_AsTheOwner_ReturnsADifferentRowVersion()
    {
        var owner = await TestAccount.SignUpAsync(api);
        var id = await TestWorkspaces.CreateAsync(owner, "Home");
        var current = await TestWorkspaces.GetAsync(owner, id);

        var response = await UpdateAsync(owner, id, "Renamed", current.RowVersion);

        var body = await response.Content.ReadFromJsonAsync<WorkspaceSummaryResponse>();
        Assert.NotEqual(current.RowVersion, body!.RowVersion);
    }

    [RequiresTestDatabaseFact]
    public async Task Update_WithAStaleRowVersion_Returns409AndKeepsTheFirstChange()
    {
        var owner = await TestAccount.SignUpAsync(api);
        var id = await TestWorkspaces.CreateAsync(owner, "Home");
        var current = await TestWorkspaces.GetAsync(owner, id);
        await UpdateAsync(owner, id, "First", current.RowVersion);

        var response = await UpdateAsync(owner, id, "Second", current.RowVersion);

        Assert.Equal(
            (HttpStatusCode.Conflict, "First"),
            (response.StatusCode, (await TestWorkspaces.ReadAsync(api, id)).Name));
    }

    [RequiresTestDatabaseFact]
    public async Task Update_WithTheRowVersionOfTheLastRead_AcceptsASecondEdit()
    {
        var owner = await TestAccount.SignUpAsync(api);
        var id = await TestWorkspaces.CreateAsync(owner, "Home");
        var first = await TestWorkspaces.GetAsync(owner, id);
        await UpdateAsync(owner, id, "First", first.RowVersion);
        var second = await TestWorkspaces.GetAsync(owner, id);

        var response = await UpdateAsync(owner, id, "Second", second.RowVersion);

        Assert.Equal(
            (HttpStatusCode.OK, "Second"),
            (response.StatusCode, (await TestWorkspaces.ReadAsync(api, id)).Name));
    }

    [RequiresTestDatabaseFact]
    public async Task Update_WithoutName_Returns400AndKeepsTheData()
    {
        var owner = await TestAccount.SignUpAsync(api);
        var id = await TestWorkspaces.CreateAsync(owner, "Home");
        var current = await TestWorkspaces.GetAsync(owner, id);

        var response = await UpdateAsync(owner, id, string.Empty, current.RowVersion);

        Assert.Equal(
            (HttpStatusCode.BadRequest, "Home"),
            (response.StatusCode, (await TestWorkspaces.ReadAsync(api, id)).Name));
    }

    [RequiresTestDatabaseFact]
    public async Task Update_AsAMemberWithoutPermission_Returns403AndKeepsTheData()
    {
        var owner = await TestAccount.SignUpAsync(api);
        var member = await TestAccount.SignUpAsync(api);
        var id = await TestWorkspaces.CreateAsync(owner, "Home");
        await TestWorkspaces.AddMemberAsync(api, id, member.Id, WorkspaceRole.Member);
        var current = await TestWorkspaces.GetAsync(member, id);

        var response = await UpdateAsync(member, id, "Renamed", current.RowVersion);

        Assert.Equal(
            (HttpStatusCode.Forbidden, "Home"),
            (response.StatusCode, (await TestWorkspaces.ReadAsync(api, id)).Name));
    }

    [RequiresTestDatabaseFact]
    public async Task Archive_AsTheOwner_Returns204AndArchivesTheWorkspace()
    {
        var owner = await TestAccount.SignUpAsync(api);
        var id = await TestWorkspaces.CreateAsync(owner, "Home");

        var response = await owner.Client.PostAsync($"{TestWorkspaces.Route}/{id}/archive", content: null);

        Assert.Equal(
            (HttpStatusCode.NoContent, WorkspaceStatus.Archived),
            (response.StatusCode, (await TestWorkspaces.ReadAsync(api, id)).Status));
    }

    [RequiresTestDatabaseFact]
    public async Task Archive_AsAnAdminWithoutPermission_Returns403AndKeepsItActive()
    {
        var owner = await TestAccount.SignUpAsync(api);
        var admin = await TestAccount.SignUpAsync(api);
        var id = await TestWorkspaces.CreateAsync(owner, "Home");
        await TestWorkspaces.AddMemberAsync(api, id, admin.Id, WorkspaceRole.Admin);

        var response = await admin.Client.PostAsync($"{TestWorkspaces.Route}/{id}/archive", content: null);

        Assert.Equal(
            (HttpStatusCode.Forbidden, WorkspaceStatus.Active),
            (response.StatusCode, (await TestWorkspaces.ReadAsync(api, id)).Status));
    }

    [RequiresTestDatabaseFact]
    public async Task Get_AWorkspaceOfAnotherUser_Returns404WithoutExposingItsData()
    {
        var owner = await TestAccount.SignUpAsync(api);
        var outsider = await TestAccount.SignUpAsync(api);
        var id = await TestWorkspaces.CreateAsync(owner, "Private name");

        var response = await outsider.Client.GetAsync($"{TestWorkspaces.Route}/{id}");

        var body = await response.Content.ReadAsStringAsync();
        Assert.Equal(
            (HttpStatusCode.NotFound, false),
            (response.StatusCode, body.Contains("Private name", StringComparison.Ordinal)));
    }

    [RequiresTestDatabaseFact]
    public async Task Update_AWorkspaceOfAnotherUser_Returns404AndKeepsTheData()
    {
        var owner = await TestAccount.SignUpAsync(api);
        var outsider = await TestAccount.SignUpAsync(api);
        var id = await TestWorkspaces.CreateAsync(owner, "Home");
        var current = await TestWorkspaces.GetAsync(owner, id);

        var response = await UpdateAsync(outsider, id, "Hijacked", current.RowVersion);

        Assert.Equal(
            (HttpStatusCode.NotFound, "Home"),
            (response.StatusCode, (await TestWorkspaces.ReadAsync(api, id)).Name));
    }

    [RequiresTestDatabaseFact]
    public async Task Archive_AWorkspaceOfAnotherUser_Returns404AndKeepsItActive()
    {
        var owner = await TestAccount.SignUpAsync(api);
        var outsider = await TestAccount.SignUpAsync(api);
        var id = await TestWorkspaces.CreateAsync(owner, "Home");

        var response = await outsider.Client.PostAsync($"{TestWorkspaces.Route}/{id}/archive", content: null);

        Assert.Equal(
            (HttpStatusCode.NotFound, WorkspaceStatus.Active),
            (response.StatusCode, (await TestWorkspaces.ReadAsync(api, id)).Status));
    }

    private static Task<HttpResponseMessage> UpdateAsync(
        TestAccount account,
        Guid workspaceId,
        string name,
        string rowVersion)
    {
        return account.Client.PutAsJsonAsync(
            $"{TestWorkspaces.Route}/{workspaceId}",
            new { name, description = "Updated", rowVersion });
    }
}
