using Life.Application.Tests.Support;
using Life.Application.Users;
using Life.Application.Workspaces;
using Life.Domain.Users;
using Life.Domain.Workspaces;
using NSubstitute;

namespace Life.Application.Tests.Workspaces;

public class DeclineWorkspaceInvitationTests
{
    private static readonly DateTimeOffset _now = new(2026, 12, 4, 12, 0, 0, TimeSpan.Zero);

    private static readonly Guid _userId = Guid.Parse("33333333-3333-3333-3333-333333333333");

    private readonly IUserRepository _users = Substitute.For<IUserRepository>();

    private readonly IWorkspaceInvitationRepository _invitations = Substitute.For<IWorkspaceInvitationRepository>();

    private readonly IVerificationTokenService _tokens = Substitute.For<IVerificationTokenService>();

    public DeclineWorkspaceInvitationTests()
    {
        _tokens.Hash("plain-token").Returns("hashed-token");
    }

    private DeclineWorkspaceInvitation CreateSut()
    {
        return new DeclineWorkspaceInvitation(
            _users,
            _invitations,
            _tokens,
            new PassThroughUnitOfWork(),
            new FixedTimeProvider(_now));
    }

    private void StoreUser(string email = "guest@life.test")
    {
        _users.FindByIdAsync(_userId, Arg.Any<CancellationToken>()).Returns(new User
        {
            Id = _userId,
            Email = email,
            Status = UserStatus.Active,
            EmailVerifiedAt = _now.UtcDateTime.AddDays(-1),
        });
    }

    private WorkspaceInvitation StoreInvitation(
        InvitationStatus status = InvitationStatus.Pending,
        int expiresInDays = 3)
    {
        var invitation = new WorkspaceInvitation
        {
            Workspace = new Workspace { Status = WorkspaceStatus.Active },
            Email = "guest@life.test",
            Status = status,
            ExpiresAt = _now.UtcDateTime.AddDays(expiresInDays),
        };
        _invitations.FindByHashAsync("hashed-token", Arg.Any<CancellationToken>()).Returns(invitation);

        return invitation;
    }

    [Fact]
    public async Task ExecuteAsync_WithAValidInvitation_MarksItDeclined()
    {
        StoreUser();
        var invitation = StoreInvitation();
        var sut = CreateSut();

        var outcome = await sut.ExecuteAsync(_userId, new InvitationAnswerRequest("plain-token"));

        Assert.Equal(
            (InvitationOutcome.Succeeded, InvitationStatus.Declined),
            (outcome, invitation.Status));
    }

    [Fact]
    public async Task ExecuteAsync_WithAnUnknownToken_ReturnsNotFound()
    {
        StoreUser();
        var sut = CreateSut();

        var outcome = await sut.ExecuteAsync(_userId, new InvitationAnswerRequest("plain-token"));

        Assert.Equal(InvitationOutcome.NotFound, outcome);
    }

    [Fact]
    public async Task ExecuteAsync_WithAnExpiredInvitation_RejectsAndStoresTheExpiredStatus()
    {
        StoreUser();
        var invitation = StoreInvitation(expiresInDays: -1);
        var sut = CreateSut();

        var outcome = await sut.ExecuteAsync(_userId, new InvitationAnswerRequest("plain-token"));

        Assert.Equal(
            (InvitationOutcome.InvitationUnavailable, InvitationStatus.Expired),
            (outcome, invitation.Status));
    }

    [Fact]
    public async Task ExecuteAsync_WithARevokedInvitation_Rejects()
    {
        StoreUser();
        StoreInvitation(InvitationStatus.Revoked);
        var sut = CreateSut();

        var outcome = await sut.ExecuteAsync(_userId, new InvitationAnswerRequest("plain-token"));

        Assert.Equal(InvitationOutcome.InvitationUnavailable, outcome);
    }

    [Fact]
    public async Task ExecuteAsync_WhenTheEmailOfTheUserIsDifferent_RejectsAndKeepsItPending()
    {
        StoreUser("other@life.test");
        var invitation = StoreInvitation();
        var sut = CreateSut();

        var outcome = await sut.ExecuteAsync(_userId, new InvitationAnswerRequest("plain-token"));

        Assert.Equal(
            (InvitationOutcome.EmailMismatch, InvitationStatus.Pending),
            (outcome, invitation.Status));
    }
}
