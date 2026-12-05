using Life.Domain.Users;
using Life.Infrastructure.Tests.Support;
using Life.Persistence.Sync;
using Life.Support;

namespace Life.Infrastructure.Tests.Persistence;

[Collection(MigratedDatabaseCollection.Name)]
public class SyncHorizonReaderTests(MigratedDatabaseFixture database)
{
    private static readonly TimeSpan _waiting = TimeSpan.FromMilliseconds(1500);

    private static User NewUser()
    {
        return new User { Email = $"{Guid.NewGuid():N}@life.test", Name = "Test user" };
    }

    private static async Task<bool> FinishesWithinAsync(Task task, TimeSpan time)
    {
        return await Task.WhenAny(task, Task.Delay(time)) == task;
    }

    [RequiresTestDatabaseFact]
    public async Task ReadAsync_AfterACommittedChange_ReturnsAtLeastItsVersion()
    {
        await using var writer = database.CreateContext();
        var user = NewUser();
        writer.Users.Add(user);
        await writer.SaveChangesAsync();
        await using var reader = database.CreateContext();

        var horizon = await new SyncHorizonReader(reader).ReadAsync();

        Assert.True(horizon >= user.SyncVersion);
    }

    [RequiresTestDatabaseFact]
    public async Task ReadAsync_WithAWriterInFlight_WaitsForItsCommit()
    {
        await using var inFlight = database.CreateContext();
        await using var transaction = await inFlight.Database.BeginTransactionAsync();
        inFlight.Users.Add(NewUser());
        await inFlight.SaveChangesAsync();
        await using var reader = database.CreateContext();

        var reading = new SyncHorizonReader(reader).ReadAsync();
        var finishedWhileWriting = await FinishesWithinAsync(reading, _waiting);
        await transaction.CommitAsync();
        var horizon = await reading;

        Assert.False(finishedWhileWriting);
        Assert.True(horizon > 0);
    }

    [RequiresTestDatabaseFact]
    public async Task ReadAsync_WhenALowerVersionCommitsAfterAHigherOne_CoversBothVersions()
    {
        await using var slow = database.CreateContext();
        await using var transaction = await slow.Database.BeginTransactionAsync();
        var slowUser = NewUser();
        slow.Users.Add(slowUser);
        await slow.SaveChangesAsync();
        await using var fast = database.CreateContext();
        var fastUser = NewUser();
        fast.Users.Add(fastUser);
        await fast.SaveChangesAsync();
        await using var reader = database.CreateContext();

        var reading = new SyncHorizonReader(reader).ReadAsync();
        var finishedWhileWriting = await FinishesWithinAsync(reading, _waiting);
        await transaction.CommitAsync();
        var horizon = await reading;

        Assert.False(finishedWhileWriting);
        Assert.True(slowUser.SyncVersion < fastUser.SyncVersion);
        Assert.True(horizon >= fastUser.SyncVersion);
    }
}
