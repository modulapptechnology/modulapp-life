using Life.Application.Email;
using Life.Application.Tests.Support;
using Life.Application.Users;
using Life.Application.Workspaces;
using Life.Domain.Users;
using Life.Domain.Workspaces;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace Life.Application.Tests.Workspaces;

public class CreateWorkspaceInvitationTests
{
    private static readonly DateTimeOffset _now = new(2026, 12, 4, 12, 0, 0, TimeSpan.Zero);

    private static readonly TimeSpan _lifetime = TimeSpan.FromDays(7);

    private static readonly Guid _workspaceId = Guid.Parse("22222222-2222-2222-2222-222222222222");

    private static readonly Guid _actorId = Guid.Parse("11111111-1111-1111-1111-111111111111");

    private readonly IWorkspaceMembershipReader _memberships = Substitute.For<IWorkspaceMembershipReader>();

    private readonly IWorkspaceRepository _workspaces = Substitute.For<IWorkspaceRepository>();

    private readonly IWorkspaceMemberRepository _members = Substitute.For<IWorkspaceMemberRepository>();

    private readonly IWorkspaceInvitationRepository _invitations = Substitute.For<IWorkspaceInvitationRepository>();

    private readonly IUserRepository _users = Substitute.For<IUserRepository>();

    private readonly IVerificationTokenService _tokens = Substitute.For<IVerificationTokenService>();

    private readonly IEmailSender _sender = Substitute.For<IEmailSender>();

    public CreateWorkspaceInvitationTests()
    {
        _tokens.Create().Returns(new VerificationToken("plain-token", "hashed-token"));
        _invitations.ListPendingAsync(_workspaceId, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new List<WorkspaceInvitation>());
        _users.FindByIdAsync(_actorId, Arg.Any<CancellationToken>())
            .Returns(new User { Id = _actorId, Name = "Ana" });
    }

    private CreateWorkspaceInvitation CreateSut(
        WorkspaceRole? actorRole = WorkspaceRole.Owner,
        WorkspaceStatus status = WorkspaceStatus.Active)
    {
        _memberships.FindRoleAsync(_workspaceId, _actorId, Arg.Any<CancellationToken>()).Returns(actorRole);
        _workspaces.FindAsync(_workspaceId, Arg.Any<CancellationToken>())
            .Returns(new Workspace { Id = _workspaceId, Name = "Casa", Status = status });

        return new CreateWorkspaceInvitation(
            _memberships,
            _workspaces,
            _members,
            _invitations,
            _users,
            _tokens,
            _sender,
            new PassThroughUnitOfWork(),
            new WorkspaceInvitationOptions(_lifetime, "https://life.test/invitations/accept"),
            new FixedTimeProvider(_now),
            NullLogger<CreateWorkspaceInvitation>.Instance);
    }

    private static CreateWorkspaceInvitationRequest Request(WorkspaceRole role = WorkspaceRole.Member)
    {
        return new CreateWorkspaceInvitationRequest(" Guest@Life.test ", role);
    }

    [Fact]
    public async Task ExecuteAsync_WithAValidRequest_StoresOnlyTheHashWithTheRoleAndTheExpiration()
    {
        WorkspaceInvitation? stored = null;
        _invitations.Add(Arg.Do<WorkspaceInvitation>(invitation => stored = invitation));
        var sut = CreateSut();

        await sut.ExecuteAsync(_actorId, _workspaceId, Request(WorkspaceRole.Admin));

        Assert.Equal(
            (
                _workspaceId,
                "Guest@Life.test",
                WorkspaceRole.Admin,
                "hashed-token",
                InvitationStatus.Pending,
                _now.UtcDateTime.Add(_lifetime)),
            (stored?.WorkspaceId, stored?.Email, stored?.Role, stored?.TokenHash, stored?.Status, stored?.ExpiresAt));
    }

    [Fact]
    public async Task ExecuteAsync_WithAValidRequest_ReturnsTheSummaryWithoutTheToken()
    {
        var sut = CreateSut();

        var result = await sut.ExecuteAsync(_actorId, _workspaceId, Request());

        Assert.Equal(
            (InvitationOutcome.Succeeded, "Guest@Life.test", InvitationStatus.Pending),
            (result.Outcome, result.Invitation?.Email, result.Invitation?.Status));
    }

    [Fact]
    public async Task ExecuteAsync_WithAValidRequest_SendsTheLinkWithThePlainToken()
    {
        EmailMessage? sent = null;
        await _sender.SendAsync(Arg.Do<EmailMessage>(message => sent = message), Arg.Any<CancellationToken>());
        var sut = CreateSut();

        await sut.ExecuteAsync(_actorId, _workspaceId, Request(), "en");

        Assert.Equal(
            (
                "Guest@Life.test",
                EmailTemplate.WorkspaceInvitation,
                "en",
                "https://life.test/invitations/accept?token=plain-token",
                "7",
                "Casa",
                "Ana"),
            (
                sent?.To,
                sent?.Template,
                sent?.Locale,
                sent?.Values[EmailValueKeys.Link],
                sent?.Values[EmailValueKeys.Days],
                sent?.Values[EmailValueKeys.Workspace],
                sent?.Values[EmailValueKeys.Inviter]));
    }

    [Fact]
    public async Task ExecuteAsync_WhenTheInviteeHasAnAccount_UsesTheLocaleOfThatAccount()
    {
        EmailMessage? sent = null;
        await _sender.SendAsync(Arg.Do<EmailMessage>(message => sent = message), Arg.Any<CancellationToken>());
        _users.FindByEmailAsync("Guest@Life.test", Arg.Any<CancellationToken>())
            .Returns(new User { Id = Guid.NewGuid(), Locale = "en" });
        var sut = CreateSut();

        await sut.ExecuteAsync(_actorId, _workspaceId, Request(), "es");

        Assert.Equal("en", sent?.Locale);
    }

    [Fact]
    public async Task ExecuteAsync_WhenAnAdminInvitesAnAdmin_Succeeds()
    {
        var sut = CreateSut(WorkspaceRole.Admin);

        var result = await sut.ExecuteAsync(_actorId, _workspaceId, Request(WorkspaceRole.Admin));

        Assert.Equal(InvitationOutcome.Succeeded, result.Outcome);
    }

    [Fact]
    public async Task ExecuteAsync_WhenTheRoleIsAboveTheOneOfTheActor_RejectsWithoutStoringNorSending()
    {
        var sut = CreateSut(WorkspaceRole.Member);

        var result = await sut.ExecuteAsync(_actorId, _workspaceId, Request(WorkspaceRole.Admin));

        Assert.Equal(InvitationOutcome.InsufficientRole, result.Outcome);
        _invitations.DidNotReceiveWithAnyArgs().Add(default!);
        await _sender.DidNotReceiveWithAnyArgs().SendAsync(default!, default);
    }

    [Fact]
    public async Task ExecuteAsync_WhenTheActorIsNotAMember_ReturnsNotFound()
    {
        var sut = CreateSut(actorRole: null);

        var result = await sut.ExecuteAsync(_actorId, _workspaceId, Request());

        Assert.Equal(InvitationOutcome.NotFound, result.Outcome);
    }

    [Fact]
    public async Task ExecuteAsync_WhenTheWorkspaceIsArchived_RejectsWithoutStoring()
    {
        var sut = CreateSut(status: WorkspaceStatus.Archived);

        var result = await sut.ExecuteAsync(_actorId, _workspaceId, Request());

        Assert.Equal(InvitationOutcome.WorkspaceArchived, result.Outcome);
        _invitations.DidNotReceiveWithAnyArgs().Add(default!);
    }

    [Fact]
    public async Task ExecuteAsync_WhenTheInviteeIsAlreadyAMember_RejectsWithoutStoring()
    {
        var invitee = new User { Id = Guid.NewGuid() };
        _users.FindByEmailAsync("Guest@Life.test", Arg.Any<CancellationToken>()).Returns(invitee);
        _members.FindAsync(_workspaceId, invitee.Id, Arg.Any<CancellationToken>())
            .Returns(new WorkspaceMember { UserId = invitee.Id });
        var sut = CreateSut();

        var result = await sut.ExecuteAsync(_actorId, _workspaceId, Request());

        Assert.Equal(InvitationOutcome.AlreadyMember, result.Outcome);
        _invitations.DidNotReceiveWithAnyArgs().Add(default!);
    }

    [Fact]
    public async Task ExecuteAsync_WhenThereIsAPendingInvitationForTheEmail_RevokesItAndIssuesANewOne()
    {
        var previous = new WorkspaceInvitation { ExpiresAt = _now.UtcDateTime.AddDays(1) };
        _invitations.ListPendingAsync(_workspaceId, "Guest@Life.test", Arg.Any<CancellationToken>())
            .Returns(new List<WorkspaceInvitation> { previous });
        var sut = CreateSut();

        await sut.ExecuteAsync(_actorId, _workspaceId, Request());

        Assert.Equal(InvitationStatus.Revoked, previous.Status);
        _invitations.ReceivedWithAnyArgs(1).Add(default!);
    }

    [Fact]
    public async Task ExecuteAsync_WhenThePreviousInvitationAlreadyExpired_MarksItExpired()
    {
        var previous = new WorkspaceInvitation { ExpiresAt = _now.UtcDateTime.AddDays(-1) };
        _invitations.ListPendingAsync(_workspaceId, "Guest@Life.test", Arg.Any<CancellationToken>())
            .Returns(new List<WorkspaceInvitation> { previous });
        var sut = CreateSut();

        await sut.ExecuteAsync(_actorId, _workspaceId, Request());

        Assert.Equal(InvitationStatus.Expired, previous.Status);
    }

    [Fact]
    public async Task ExecuteAsync_WhenTheEmailCannotBeSent_StillSucceeds()
    {
        _sender.SendAsync(Arg.Any<EmailMessage>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException("smtp down"));
        var sut = CreateSut();

        var result = await sut.ExecuteAsync(_actorId, _workspaceId, Request());

        Assert.Equal(InvitationOutcome.Succeeded, result.Outcome);
    }
}
