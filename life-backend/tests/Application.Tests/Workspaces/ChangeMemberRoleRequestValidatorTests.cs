using Life.Application.Workspaces;
using Life.Domain.Workspaces;

namespace Life.Application.Tests.Workspaces;

public class ChangeMemberRoleRequestValidatorTests
{
    private readonly ChangeMemberRoleRequestValidator _validator = new();

    [Theory]
    [InlineData(WorkspaceRole.Member)]
    [InlineData(WorkspaceRole.Admin)]
    public void Validate_WithAnAssignableRole_IsValid(WorkspaceRole role)
    {
        var request = new ChangeMemberRoleRequest(role);

        var result = _validator.Validate(request);

        Assert.True(result.IsValid);
    }

    [Theory]
    [InlineData(WorkspaceRole.Owner)]
    [InlineData((WorkspaceRole)99)]
    public void Validate_WithOwnerOrAnUnknownRole_FailsOnTheRole(WorkspaceRole role)
    {
        var request = new ChangeMemberRoleRequest(role);

        var result = _validator.Validate(request);

        Assert.Equal(
            [nameof(ChangeMemberRoleRequest.Role)],
            result.Errors.Select(error => error.PropertyName));
    }
}
