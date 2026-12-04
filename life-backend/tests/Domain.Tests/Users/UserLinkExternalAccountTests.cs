using Life.Domain.Users;

namespace Life.Domain.Tests.Users;

public class UserLinkExternalAccountTests
{
    private static readonly DateTime _now = new(2026, 11, 20, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void LinkExternalAccount_WithAProviderAccount_AddsItToTheUser()
    {
        var user = new User { Id = Guid.NewGuid() };

        user.LinkExternalAccount("Google", "google-user-1", _now);

        var account = Assert.Single(user.ExternalAccounts);
        Assert.Equal((user.Id, "Google", "google-user-1"), (account.UserId, account.Provider, account.ProviderUserId));
    }

    [Fact]
    public void LinkExternalAccount_WhenTheEmailWasNotVerified_VerifiesItAndActivatesTheUser()
    {
        var user = new User { Status = UserStatus.Pending };

        user.LinkExternalAccount("Apple", "apple-user-1", _now);

        Assert.Equal((_now, UserStatus.Active), (user.EmailVerifiedAt, user.Status));
    }

    [Fact]
    public void LinkExternalAccount_WhenTheEmailWasAlreadyVerified_KeepsTheOriginalVerification()
    {
        var verifiedAt = _now.AddDays(-3);
        var user = new User { Status = UserStatus.Active, EmailVerifiedAt = verifiedAt };

        user.LinkExternalAccount("Google", "google-user-1", _now);

        Assert.Equal(verifiedAt, user.EmailVerifiedAt);
    }
}
