using Life.Application.Email;
using Life.Application.Tests.Support;
using Life.Application.Users;
using Life.Domain.Users;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace Life.Application.Tests.Users;

public class ResendVerificationCodeTests
{
    private static readonly DateTimeOffset _now = new(2026, 11, 20, 12, 0, 0, TimeSpan.Zero);

    private static readonly TimeSpan _lifetime = TimeSpan.FromMinutes(15);

    private readonly IUserRepository _users = Substitute.For<IUserRepository>();

    private readonly IVerificationTokenService _tokens = Substitute.For<IVerificationTokenService>();

    private readonly IEmailSender _sender = Substitute.For<IEmailSender>();

    public ResendVerificationCodeTests()
    {
        _tokens.CreateCode().Returns(new VerificationToken("123456", "hashed-code"));
    }

    private ResendVerificationCode CreateSut()
    {
        return new ResendVerificationCode(
            _users,
            _tokens,
            _sender,
            new PassThroughUnitOfWork(),
            new EmailVerificationOptions(_lifetime),
            new FixedTimeProvider(_now),
            NullLogger<ResendVerificationCode>.Instance);
    }

    private User StoreUser(UserStatus status = UserStatus.Pending, DateTime? verifiedAt = null, string? locale = null)
    {
        var user = new User
        {
            Id = Guid.NewGuid(),
            Email = "person@life.test",
            Status = status,
            EmailVerifiedAt = verifiedAt,
            Locale = locale,
        };
        _users.FindByEmailAsync("person@life.test", Arg.Any<CancellationToken>()).Returns(user);

        return user;
    }

    [Fact]
    public async Task ExecuteAsync_WithAnUnverifiedEmail_StoresOnlyTheHashOfTheCodeWithItsExpiration()
    {
        var user = StoreUser();
        EmailVerificationToken? stored = null;
        _users.AddVerificationToken(Arg.Do<EmailVerificationToken>(token => stored = token));
        var sut = CreateSut();

        await sut.ExecuteAsync(new ResendVerificationCodeRequest(" person@life.test "));

        Assert.Equal(
            (user.Id, "hashed-code", _now.UtcDateTime.Add(_lifetime), null),
            (stored?.UserId, stored?.TokenHash, stored?.ExpiresAt, stored?.UsedAt));
    }

    [Fact]
    public async Task ExecuteAsync_WithAnUnverifiedEmail_SendsTheCodeInTheUserLanguage()
    {
        StoreUser(locale: "en");
        EmailMessage? sent = null;
        await _sender.SendAsync(Arg.Do<EmailMessage>(message => sent = message), Arg.Any<CancellationToken>());
        var sut = CreateSut();

        await sut.ExecuteAsync(new ResendVerificationCodeRequest("person@life.test"), "es");

        Assert.Equal(
            ("person@life.test", EmailTemplate.EmailVerification, "123456", "en"),
            (sent?.To, sent?.Template, sent?.Values[EmailValueKeys.Code], sent?.Locale));
    }

    [Fact]
    public async Task ExecuteAsync_WithAnUnknownEmail_StoresNothingAndSendsNothing()
    {
        var sut = CreateSut();

        await sut.ExecuteAsync(new ResendVerificationCodeRequest("nobody@life.test"));

        _users.DidNotReceiveWithAnyArgs().AddVerificationToken(default!);
        await _sender.DidNotReceiveWithAnyArgs().SendAsync(default!, default);
    }

    [Fact]
    public async Task ExecuteAsync_WithAnAlreadyVerifiedEmail_StoresNothingAndSendsNothing()
    {
        StoreUser(UserStatus.Active, _now.UtcDateTime.AddDays(-1));
        var sut = CreateSut();

        await sut.ExecuteAsync(new ResendVerificationCodeRequest("person@life.test"));

        _users.DidNotReceiveWithAnyArgs().AddVerificationToken(default!);
        await _sender.DidNotReceiveWithAnyArgs().SendAsync(default!, default);
    }

    [Fact]
    public async Task ExecuteAsync_WithABlockedUser_StoresNothingAndSendsNothing()
    {
        StoreUser(UserStatus.Blocked);
        var sut = CreateSut();

        await sut.ExecuteAsync(new ResendVerificationCodeRequest("person@life.test"));

        _users.DidNotReceiveWithAnyArgs().AddVerificationToken(default!);
        await _sender.DidNotReceiveWithAnyArgs().SendAsync(default!, default);
    }

    [Fact]
    public async Task ExecuteAsync_WhenTheEmailCannotBeSent_CompletesWithoutThrowing()
    {
        StoreUser();
        _sender.SendAsync(Arg.Any<EmailMessage>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException("smtp down"));
        var sut = CreateSut();

        var exception = await Record.ExceptionAsync(
            () => sut.ExecuteAsync(new ResendVerificationCodeRequest("person@life.test")));

        Assert.Null(exception);
    }
}
