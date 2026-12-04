using Life.Application.Common;
using Life.Application.Tests.Support;
using Life.Application.Users;
using Life.Application.Workspaces;
using Life.Domain.Users;
using Life.Domain.Workspaces;
using NSubstitute;

namespace Life.Application.Tests.Workspaces;

public class AcceptWorkspaceInvitationTests
{
    private static readonly DateTimeOffset _now = new(2026, 12, 4, 12, 0, 0, TimeSpan.Zero);

    private static readonly Guid _workspaceId = Guid.Parse("22222222-2222-2222-2222-222222222222");

    private static readonly Guid _userId = Guid.Parse("33333333-3333-3333-3333-333333333333");

    private readonly IUserRepository _users = Substitute.For<IUserRepository>();

    private readonly IWorkspaceInvitationRepository _invitations = Substitute.For<IWorkspaceInvitationRepository>();

    private readonly IWorkspaceMemberRepository _members = Substitute.For<IWorkspaceMemberRepository>();

    private readonly IVerificationTokenService _tokens = Substitute.For<IVerificationTokenService>();

    public AcceptWorkspaceInvitationTests()
    {
        _tokens.Hash("plain-token").Returns("hashed-token");
    }

    private AcceptWorkspaceInvitation CreateSut(IUnitOfWork? unitOfWork = null)
    {
        return new AcceptWorkspaceInvitation(
            _users,
            _invitations,
            _members,
            _tokens,
            unitOfWork ?? new PassThroughUnitOfWork(),
            new FixedTimeProvider(_now));
    }

    private void StoreUser(
        string email = "guest@life.test",
        bool verified = true,
        UserStatus status = UserStatus.Active)
    {
        _users.FindByIdAsync(_userId, Arg.Any<CancellationToken>()).Returns(new User
        {
            Id = _userId,
            Email = email,
            Status = status,
            EmailVerifiedAt = verified ? _now.UtcDateTime.AddDays(-1) : null,
        });
    }

    private WorkspaceInvitation StoreInvitation(
        InvitationStatus status = InvitationStatus.Pending,
        int expiresInDays = 3,
        WorkspaceStatus workspaceStatus = WorkspaceStatus.Active)
    {
        var invitation = new WorkspaceInvitation
        {
            WorkspaceId = _workspaceId,
            Workspace = new Workspace { Id = _workspaceId, Status = workspaceStatus },
            Email = "Guest@Life.test",
            Role = WorkspaceRole.Admin,
            Status = status,
            ExpiresAt = _now.UtcDateTime.AddDays(expiresInDays),
        };
        _invitations.FindByHashAsync("hashed-token", Arg.Any<CancellationToken>()).Returns(invitation);

        return invitation;
    }

    [Fact]
    public async Task ExecuteAsync_WithAValidInvitation_AddsTheMemberWithTheInvitedRole()
    {
        StoreUser();
        StoreInvitation();
        WorkspaceMember? added = null;
        _members.Add(Arg.Do<WorkspaceMember>(member => added = member));
        var sut = CreateSut();

        await sut.ExecuteAsync(_userId, new InvitationAnswerRequest("plain-token"));

        Assert.Equal(
            (_workspaceId, _userId, WorkspaceRole.Admin),
            (added?.WorkspaceId, added?.UserId, added?.Role));
    }

    [Fact]
    public async Task ExecuteAsync_WithAValidInvitation_MarksItAcceptedAndReturnsTheWorkspace()
    {
        StoreUser();
        var invitation = StoreInvitation();
        var sut = CreateSut();

        var result = await sut.ExecuteAsync(_userId, new InvitationAnswerRequest("plain-token"));

        Assert.Equal(
            (InvitationOutcome.Succeeded, _workspaceId, InvitationStatus.Accepted),
            (result.Outcome, result.WorkspaceId, invitation.Status));
    }

    [Fact]
    public async Task ExecuteAsync_WhenTheUserIsAlreadyAMember_AcceptsWithoutAddingAnotherMembership()
    {
        StoreUser();
        var invitation = StoreInvitation();
        _members.FindAsync(_workspaceId, _userId, Arg.Any<CancellationToken>())
            .Returns(new WorkspaceMember { UserId = _userId });
        var sut = CreateSut();

        await sut.ExecuteAsync(_userId, new InvitationAnswerRequest("plain-token"));

        Assert.Equal(InvitationStatus.Accepted, invitation.Status);
        _members.DidNotReceiveWithAnyArgs().Add(default!);
    }

    [Fact]
    public async Task ExecuteAsync_WithAnUnknownToken_ReturnsNotFound()
    {
        StoreUser();
        var sut = CreateSut();

        var result = await sut.ExecuteAsync(_userId, new InvitationAnswerRequest("plain-token"));

        Assert.Equal(InvitationOutcome.NotFound, result.Outcome);
    }

    [Fact]
    public async Task ExecuteAsync_WithAnExpiredInvitation_RejectsAndStoresTheExpiredStatus()
    {
        StoreUser();
        var invitation = StoreInvitation(expiresInDays: -1);
        var sut = CreateSut();

        var result = await sut.ExecuteAsync(_userId, new InvitationAnswerRequest("plain-token"));

        Assert.Equal(
            (InvitationOutcome.InvitationUnavailable, InvitationStatus.Expired),
            (result.Outcome, invitation.Status));
        _members.DidNotReceiveWithAnyArgs().Add(default!);
    }

    [Theory]
    [InlineData(InvitationStatus.Accepted)]
    [InlineData(InvitationStatus.Revoked)]
    [InlineData(InvitationStatus.Declined)]
    public async Task ExecuteAsync_WithAClosedInvitation_RejectsWithoutAddingTheMember(InvitationStatus status)
    {
        StoreUser();
        StoreInvitation(status);
        var sut = CreateSut();

        var result = await sut.ExecuteAsync(_userId, new InvitationAnswerRequest("plain-token"));

        Assert.Equal(InvitationOutcome.InvitationUnavailable, result.Outcome);
        _members.DidNotReceiveWithAnyArgs().Add(default!);
    }

    [Fact]
    public async Task ExecuteAsync_WhenTheWorkspaceIsArchived_RejectsWithoutAddingTheMember()
    {
        StoreUser();
        StoreInvitation(workspaceStatus: WorkspaceStatus.Archived);
        var sut = CreateSut();

        var result = await sut.ExecuteAsync(_userId, new InvitationAnswerRequest("plain-token"));

        Assert.Equal(InvitationOutcome.InvitationUnavailable, result.Outcome);
        _members.DidNotReceiveWithAnyArgs().Add(default!);
    }

    [Fact]
    public async Task ExecuteAsync_WhenTheEmailOfTheUserIsDifferent_RejectsAndKeepsItPending()
    {
        StoreUser("other@life.test");
        var invitation = StoreInvitation();
        var sut = CreateSut();

        var result = await sut.ExecuteAsync(_userId, new InvitationAnswerRequest("plain-token"));

        Assert.Equal(
            (InvitationOutcome.EmailMismatch, InvitationStatus.Pending),
            (result.Outcome, invitation.Status));
        _members.DidNotReceiveWithAnyArgs().Add(default!);
    }

    [Fact]
    public async Task ExecuteAsync_WhenTheEmailIsNotVerified_Rejects()
    {
        StoreUser(verified: false);
        StoreInvitation();
        var sut = CreateSut();

        var result = await sut.ExecuteAsync(_userId, new InvitationAnswerRequest("plain-token"));

        Assert.Equal(InvitationOutcome.EmailMismatch, result.Outcome);
    }

    [Fact]
    public async Task ExecuteAsync_WhenTheUserIsBlocked_Rejects()
    {
        StoreUser(status: UserStatus.Blocked);
        StoreInvitation();
        var sut = CreateSut();

        var result = await sut.ExecuteAsync(_userId, new InvitationAnswerRequest("plain-token"));

        Assert.Equal(InvitationOutcome.EmailMismatch, result.Outcome);
    }

    [Fact]
    public async Task ExecuteAsync_WhenAnotherRequestUsedTheInvitationFirst_ReturnsUnavailable()
    {
        var unitOfWork = Substitute.For<IUnitOfWork>();
        unitOfWork.ExecuteInTransactionAsync(
                Arg.Any<Func<CancellationToken, Task<AcceptWorkspaceInvitationResult>>>(),
                Arg.Any<CancellationToken>())
            .Returns<Task<AcceptWorkspaceInvitationResult>>(
                _ => throw new ConcurrencyConflictException(new InvalidOperationException()));
        var sut = CreateSut(unitOfWork);

        var result = await sut.ExecuteAsync(_userId, new InvitationAnswerRequest("plain-token"));

        Assert.Equal(InvitationOutcome.InvitationUnavailable, result.Outcome);
    }
}
