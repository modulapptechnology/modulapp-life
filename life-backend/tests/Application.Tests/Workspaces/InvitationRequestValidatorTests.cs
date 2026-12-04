using Life.Application.Workspaces;
using Life.Domain.Workspaces;

namespace Life.Application.Tests.Workspaces;

public class InvitationRequestValidatorTests
{
    private readonly CreateWorkspaceInvitationRequestValidator _createValidator = new();

    private readonly InvitationAnswerRequestValidator _answerValidator = new();

    [Theory]
    [InlineData(WorkspaceRole.Member)]
    [InlineData(WorkspaceRole.Admin)]
    public void Validate_WithAnEmailAndAnAssignableRole_IsValid(WorkspaceRole role)
    {
        var request = new CreateWorkspaceInvitationRequest("guest@life.test", role);

        var result = _createValidator.Validate(request);

        Assert.True(result.IsValid);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not-an-email")]
    public void Validate_WithAnInvalidEmail_FailsOnTheEmail(string email)
    {
        var request = new CreateWorkspaceInvitationRequest(email, WorkspaceRole.Member);

        var result = _createValidator.Validate(request);

        Assert.Equal(
            [nameof(CreateWorkspaceInvitationRequest.Email)],
            result.Errors.Select(error => error.PropertyName).Distinct());
    }

    [Theory]
    [InlineData(WorkspaceRole.Owner)]
    [InlineData((WorkspaceRole)99)]
    public void Validate_WithOwnerOrAnUnknownRole_FailsOnTheRole(WorkspaceRole role)
    {
        var request = new CreateWorkspaceInvitationRequest("guest@life.test", role);

        var result = _createValidator.Validate(request);

        Assert.Equal(
            [nameof(CreateWorkspaceInvitationRequest.Role)],
            result.Errors.Select(error => error.PropertyName));
    }

    [Fact]
    public void Validate_WithAToken_IsValid()
    {
        var request = new InvitationAnswerRequest("token-value");

        var result = _answerValidator.Validate(request);

        Assert.True(result.IsValid);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Validate_WithAnEmptyToken_FailsOnTheToken(string token)
    {
        var request = new InvitationAnswerRequest(token);

        var result = _answerValidator.Validate(request);

        Assert.Equal(
            [nameof(InvitationAnswerRequest.Token)],
            result.Errors.Select(error => error.PropertyName).Distinct());
    }

    [Fact]
    public void Validate_WithATokenOverTheMaximumLength_FailsOnTheToken()
    {
        var request = new InvitationAnswerRequest(new string('a', InvitationAnswerRequestValidator.TokenMaxLength + 1));

        var result = _answerValidator.Validate(request);

        Assert.False(result.IsValid);
    }
}
