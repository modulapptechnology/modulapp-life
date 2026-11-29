using Life.Application.Users;
using Life.Domain.Users;
using Life.Infrastructure.Tests.Support;
using Life.Persistence;
using Life.Support;
using Microsoft.EntityFrameworkCore;

namespace Life.Infrastructure.Tests.Persistence;

[Collection(MigratedDatabaseCollection.Name)]
public class UserRepositoryTests(MigratedDatabaseFixture database)
{
    private static User NewUser(string? email = null)
    {
        return new User { Email = email ?? $"{Guid.NewGuid():N}@life.test" };
    }

    private static EmailVerificationToken NewToken(User user, string? hash = null)
    {
        return new EmailVerificationToken
        {
            User = user,
            TokenHash = hash ?? Guid.NewGuid().ToString("N"),
            ExpiresAt = DateTime.UtcNow.AddHours(1),
        };
    }

    [RequiresTestDatabaseFact]
    public async Task AddAsync_WithNewUser_StoresTheUserAndItsTokenHash()
    {
        var user = NewUser();
        var token = NewToken(user, "stored-hash-" + Guid.NewGuid().ToString("N"));
        await using var context = database.CreateContext();
        var repository = new UserRepository(context);

        await repository.AddAsync(user, token);

        await using var reader = database.CreateContext();
        var stored = await reader.EmailVerificationTokens.AsNoTracking()
            .SingleAsync(candidate => candidate.UserId == user.Id);
        Assert.Equal((token.TokenHash, false), (stored.TokenHash, stored.UsedAt.HasValue));
    }

    [RequiresTestDatabaseFact]
    public async Task AddAsync_WithAnEmailThatDiffersOnlyInCase_ThrowsDuplicateEmailException()
    {
        var email = $"{Guid.NewGuid():N}@life.test";
        var original = NewUser(email);
        await using var first = database.CreateContext();
        await new UserRepository(first).AddAsync(original, NewToken(original));
        await using var second = database.CreateContext();
        var repository = new UserRepository(second);
        var duplicate = NewUser(email.ToUpperInvariant());

        var action = () => repository.AddAsync(duplicate, NewToken(duplicate));

        await Assert.ThrowsAsync<DuplicateEmailException>(action);
    }

    [RequiresTestDatabaseFact]
    public async Task FindLatestVerificationTokenAsync_WithKnownEmail_ReturnsTheTokenWithItsUser()
    {
        var user = NewUser();
        var token = NewToken(user);
        await using var writer = database.CreateContext();
        await new UserRepository(writer).AddAsync(user, token);
        await using var context = database.CreateContext();
        var repository = new UserRepository(context);

        var found = await repository.FindLatestVerificationTokenAsync(user.Email.ToUpperInvariant());

        Assert.Equal(user.Email, found?.User?.Email);
    }

    [RequiresTestDatabaseFact]
    public async Task FindLatestVerificationTokenAsync_WithUnknownEmail_ReturnsNull()
    {
        await using var context = database.CreateContext();
        var repository = new UserRepository(context);

        var found = await repository.FindLatestVerificationTokenAsync("unknown@life.test");

        Assert.Null(found);
    }

    [RequiresTestDatabaseFact]
    public async Task FindByEmailAsync_WithTheEmailInDifferentCase_ReturnsTheUser()
    {
        var user = NewUser();
        await using var writer = database.CreateContext();
        await new UserRepository(writer).AddAsync(user, NewToken(user));
        await using var context = database.CreateContext();
        var repository = new UserRepository(context);

        var found = await repository.FindByEmailAsync(user.Email.ToUpperInvariant());

        Assert.Equal(user.Id, found?.Id);
    }

    [RequiresTestDatabaseFact]
    public async Task FindByEmailAsync_WithUnknownEmail_ReturnsNull()
    {
        await using var context = database.CreateContext();
        var repository = new UserRepository(context);

        var found = await repository.FindByEmailAsync($"{Guid.NewGuid():N}@life.test");

        Assert.Null(found);
    }

    [RequiresTestDatabaseFact]
    public async Task AddLoginAttempt_WithUserAndOutcome_StoresTheAttemptWhenSaving()
    {
        var user = NewUser();
        await using var writer = database.CreateContext();
        var repository = new UserRepository(writer);
        await repository.AddAsync(user, NewToken(user));

        repository.AddLoginAttempt(new LoginAttempt
        {
            UserId = user.Id,
            Email = user.Email,
            IpAddress = "10.0.0.1",
            Outcome = LoginOutcome.InvalidCredentials,
            OccurredAt = DateTime.UtcNow,
        });
        await writer.SaveChangesAsync();

        await using var reader = database.CreateContext();
        var stored = await reader.LoginAttempts.AsNoTracking().SingleAsync(attempt => attempt.UserId == user.Id);
        Assert.Equal(("10.0.0.1", LoginOutcome.InvalidCredentials), (stored.IpAddress, stored.Outcome));
    }

    [RequiresTestDatabaseFact]
    public async Task AddLoginAttempt_WithoutUser_StoresTheAttemptForAnUnknownEmail()
    {
        var email = $"{Guid.NewGuid():N}@life.test";
        await using var writer = database.CreateContext();
        var repository = new UserRepository(writer);

        repository.AddLoginAttempt(new LoginAttempt
        {
            Email = email,
            Outcome = LoginOutcome.InvalidCredentials,
            OccurredAt = DateTime.UtcNow,
        });
        await writer.SaveChangesAsync();

        await using var reader = database.CreateContext();
        var stored = await reader.LoginAttempts.AsNoTracking().SingleAsync(attempt => attempt.Email == email);
        Assert.Null(stored.UserId);
    }

    [RequiresTestDatabaseFact]
    public async Task AddLoginAttempt_WithAnUnknownOutcome_IsRejectedByTheDatabase()
    {
        await using var context = database.CreateContext();
        new UserRepository(context).AddLoginAttempt(new LoginAttempt
        {
            Email = $"{Guid.NewGuid():N}@life.test",
            Outcome = (LoginOutcome)99,
            OccurredAt = DateTime.UtcNow,
        });

        await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
    }

    [RequiresTestDatabaseFact]
    public async Task AddLoginAttempt_WithAMissingUser_IsRejectedByTheDatabase()
    {
        await using var context = database.CreateContext();
        new UserRepository(context).AddLoginAttempt(new LoginAttempt
        {
            UserId = Guid.NewGuid(),
            Email = $"{Guid.NewGuid():N}@life.test",
            Outcome = LoginOutcome.InvalidCredentials,
            OccurredAt = DateTime.UtcNow,
        });

        await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
    }

    [RequiresTestDatabaseFact]
    public async Task SaveChangesAsync_WithAVerificationTokenOfAMissingUser_IsRejectedByTheDatabase()
    {
        await using var context = database.CreateContext();
        context.EmailVerificationTokens.Add(new EmailVerificationToken
        {
            UserId = Guid.NewGuid(),
            TokenHash = Guid.NewGuid().ToString("N"),
            ExpiresAt = DateTime.UtcNow.AddHours(1),
        });

        await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
    }
}
