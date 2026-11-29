using Life.Domain.Users;
using Life.Infrastructure.Tests.Support;
using Life.Persistence;
using Life.Support;
using Microsoft.EntityFrameworkCore;

namespace Life.Infrastructure.Tests.Persistence;

[Collection(MigratedDatabaseCollection.Name)]
public class PasswordResetRepositoryTests(MigratedDatabaseFixture database)
{
    private static PasswordResetToken NewToken(Guid userId, string? hash = null)
    {
        return new PasswordResetToken
        {
            UserId = userId,
            TokenHash = hash ?? Guid.NewGuid().ToString("N"),
            ExpiresAt = DateTime.UtcNow.AddHours(1),
        };
    }

    private async Task<User> StoreUserAsync()
    {
        var user = new User { Email = $"{Guid.NewGuid():N}@life.test", Name = "Test user" };
        await using var context = database.CreateContext();
        context.Users.Add(user);
        await context.SaveChangesAsync();

        return user;
    }

    private async Task<PasswordResetToken> StoreTokenAsync(PasswordResetToken token)
    {
        await using var context = database.CreateContext();
        new PasswordResetRepository(context).Add(token);
        await context.SaveChangesAsync();

        return token;
    }

    [RequiresTestDatabaseFact]
    public async Task FindByHashAsync_WithKnownHash_ReturnsTheTokenWithItsUser()
    {
        var user = await StoreUserAsync();
        var stored = await StoreTokenAsync(NewToken(user.Id));
        await using var context = database.CreateContext();
        var repository = new PasswordResetRepository(context);

        var found = await repository.FindByHashAsync(stored.TokenHash);

        Assert.Equal((stored.Id, user.Id), (found!.Id, found.User!.Id));
    }

    [RequiresTestDatabaseFact]
    public async Task FindByHashAsync_WithUnknownHash_ReturnsNull()
    {
        await using var context = database.CreateContext();
        var repository = new PasswordResetRepository(context);

        var found = await repository.FindByHashAsync(Guid.NewGuid().ToString("N"));

        Assert.Null(found);
    }

    [RequiresTestDatabaseFact]
    public async Task ListPendingAsync_WithUsedAndForeignTokens_ReturnsOnlyThePendingOnesOfTheUser()
    {
        var user = await StoreUserAsync();
        var other = await StoreUserAsync();
        var pending = await StoreTokenAsync(NewToken(user.Id));
        var used = NewToken(user.Id);
        used.UsedAt = DateTime.UtcNow;
        await StoreTokenAsync(used);
        await StoreTokenAsync(NewToken(other.Id));
        await using var context = database.CreateContext();
        var repository = new PasswordResetRepository(context);

        var tokens = await repository.ListPendingAsync(user.Id);

        Assert.Equal(pending.Id, Assert.Single(tokens).Id);
    }

    [RequiresTestDatabaseFact]
    public async Task Add_WithARepeatedTokenHash_IsRejectedByTheDatabase()
    {
        var user = await StoreUserAsync();
        var stored = await StoreTokenAsync(NewToken(user.Id));
        await using var context = database.CreateContext();
        new PasswordResetRepository(context).Add(NewToken(user.Id, stored.TokenHash));

        var repeated = () => context.SaveChangesAsync();

        await Assert.ThrowsAsync<DbUpdateException>(repeated);
    }

    [RequiresTestDatabaseFact]
    public async Task Add_WithAMissingUser_IsRejectedByTheDatabase()
    {
        await using var context = database.CreateContext();
        new PasswordResetRepository(context).Add(NewToken(Guid.NewGuid()));

        var orphan = () => context.SaveChangesAsync();

        await Assert.ThrowsAsync<DbUpdateException>(orphan);
    }
}
