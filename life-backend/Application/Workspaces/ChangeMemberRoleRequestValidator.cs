using FluentValidation;
using Life.Domain.Workspaces;

namespace Life.Application.Workspaces;

public sealed class ChangeMemberRoleRequestValidator : AbstractValidator<ChangeMemberRoleRequest>
{
    public ChangeMemberRoleRequestValidator()
    {
        RuleFor(request => request.Role)
            .Must(role => role is WorkspaceRole.Member or WorkspaceRole.Admin)
            .WithMessage("El rol debe ser Member o Admin.");
    }
}
