using Life.Domain.Users;
using Life.Domain.Workspaces;
using Life.Infrastructure.Tests.Support;
using Life.Persistence;
using Life.Support;

namespace Life.Infrastructure.Tests.Persistence;

[Collection(MigratedDatabaseCollection.Name)]
public class WorkspaceMembershipReaderTests(MigratedDatabaseFixture database)
{
    private static User NewUser(string name)
    {
        return new User { Email = $"{Guid.NewGuid():N}@life.test", Name = name };
    }

    private async Task<Workspace> StoreWorkspaceAsync(params (User User, WorkspaceRole Role)[] members)
    {
        await using var context = database.CreateContext();
        context.Users.AddRange(members.Select(member => member.User));
        await context.SaveChangesAsync();
        var workspace = new Workspace
        {
            Name = "Home",
            OwnerId = members[0].User.Id,
            Members =
            [
                .. members.Select(
                    member => new WorkspaceMember { UserId = member.User.Id, Role = member.Role }),
            ],
        };
        context.Workspaces.Add(workspace);
        await context.SaveChangesAsync();

        return workspace;
    }

    private async Task RemoveMemberAsync(Guid workspaceId, Guid userId)
    {
        await using var context = database.CreateContext();
        var member = context.WorkspaceMembers.Single(
            candidate => candidate.WorkspaceId == workspaceId && candidate.UserId == userId);
        context.WorkspaceMembers.Remove(member);
        await context.SaveChangesAsync();
    }

    [RequiresTestDatabaseFact]
    public async Task FindRoleAsync_WithAMemberOfTheWorkspace_ReturnsItsRole()
    {
        var admin = NewUser("Admin");
        var workspace = await StoreWorkspaceAsync(
            (NewUser("Owner"), WorkspaceRole.Owner),
            (admin, WorkspaceRole.Admin));
        await using var context = database.CreateContext();
        var reader = new WorkspaceMembershipReader(context);

        var role = await reader.FindRoleAsync(workspace.Id, admin.Id);

        Assert.Equal(WorkspaceRole.Admin, role);
    }

    [RequiresTestDatabaseFact]
    public async Task FindRoleAsync_WithAMemberOfAnotherWorkspace_ReturnsNull()
    {
        var outsider = NewUser("Outsider");
        var workspace = await StoreWorkspaceAsync((NewUser("Owner"), WorkspaceRole.Owner));
        await StoreWorkspaceAsync((outsider, WorkspaceRole.Owner));
        await using var context = database.CreateContext();
        var reader = new WorkspaceMembershipReader(context);

        var role = await reader.FindRoleAsync(workspace.Id, outsider.Id);

        Assert.Null(role);
    }

    [RequiresTestDatabaseFact]
    public async Task FindRoleAsync_WithARemovedMember_ReturnsNull()
    {
        var removed = NewUser("Removed");
        var workspace = await StoreWorkspaceAsync(
            (NewUser("Owner"), WorkspaceRole.Owner),
            (removed, WorkspaceRole.Member));
        await RemoveMemberAsync(workspace.Id, removed.Id);
        await using var context = database.CreateContext();
        var reader = new WorkspaceMembershipReader(context);

        var role = await reader.FindRoleAsync(workspace.Id, removed.Id);

        Assert.Null(role);
    }

    [RequiresTestDatabaseFact]
    public async Task ListMembersAsync_WithActiveAndRemovedMembers_ReturnsTheActiveOnesOrderedByName()
    {
        var removed = NewUser("Bruno");
        var workspace = await StoreWorkspaceAsync(
            (NewUser("Carla"), WorkspaceRole.Owner),
            (NewUser("Ana"), WorkspaceRole.Member),
            (removed, WorkspaceRole.Member));
        await StoreWorkspaceAsync((NewUser("Diego"), WorkspaceRole.Owner));
        await RemoveMemberAsync(workspace.Id, removed.Id);
        await using var context = database.CreateContext();
        var reader = new WorkspaceMembershipReader(context);

        var members = await reader.ListMembersAsync(workspace.Id);

        Assert.Equal(
            [("Ana", WorkspaceRole.Member), ("Carla", WorkspaceRole.Owner)],
            members.Select(member => (member.Name, member.Role)));
    }
}
