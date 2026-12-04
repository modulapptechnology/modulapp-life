using Life.Infrastructure.Tests.Support;
using Life.Persistence;
using Life.Support;
using Microsoft.EntityFrameworkCore;

namespace Life.Infrastructure.Tests.Persistence;

public class MigrationsTests : IAsyncLifetime
{
    private readonly TestDatabase? _database = TestConfiguration.IsConfigured()
        ? new TestDatabase(
            TestDatabaseOptions.FromConfiguration(TestConfiguration.Build(), "InfrastructureMigrations"))
        : null;

    public Task InitializeAsync()
    {
        return _database?.PrepareEmptyAsync() ?? Task.CompletedTask;
    }

    public Task DisposeAsync()
    {
        return _database?.CleanAsync() ?? Task.CompletedTask;
    }

    [RequiresTestDatabaseFact]
    public async Task MigrateAsync_OnAnEmptyDatabase_AppliesEveryMigrationInOrder()
    {
        await using var context = CreateContext();

        await context.Database.MigrateAsync();
        var applied = await context.Database.GetAppliedMigrationsAsync();

        Assert.Equal(context.Database.GetMigrations(), applied);
    }

    [RequiresTestDatabaseFact]
    public async Task MigrateAsync_OnAnEmptyDatabase_LeavesNoPendingMigrationsAndMatchesTheModel()
    {
        await using var context = CreateContext();

        await context.Database.MigrateAsync();
        var pending = await context.Database.GetPendingMigrationsAsync();

        Assert.Equal((0, false), (pending.Count(), context.Database.HasPendingModelChanges()));
    }

    [RequiresTestDatabaseFact]
    public async Task MigrateAsync_OnAnEmptyDatabase_CreatesTheUserTables()
    {
        await using var context = CreateContext();

        await context.Database.MigrateAsync();
        var tables = await context.Database
            .SqlQuery<string>(
                $"""SELECT table_name AS "Value" FROM information_schema.tables WHERE table_schema = 'public'""")
            .ToListAsync();

        var businessTables = tables.Where(name => name != "__EFMigrationsHistory").Order();

        Assert.Equal(
            [
                "AuditEvents",
                "EmailVerificationTokens",
                "EventRecurrences",
                "Events",
                "EventTaskLinks",
                "ExternalAccounts",
                "LoginAttempts",
                "PasswordResetTokens",
                "RefreshTokens",
                "SyncOperationLogs",
                "TaskLinks",
                "TaskRecurrences",
                "Tasks",
                "Users",
                "WorkspaceInvitations",
                "WorkspaceMembers",
                "Workspaces",
            ],
            businessTables);
    }

    private LifeDbContext CreateContext()
    {
        return TestLifeDbContext.Create(_database!.ConnectionString);
    }
}
