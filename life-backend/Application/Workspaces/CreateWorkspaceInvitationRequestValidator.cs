using FluentValidation;
using Life.Application.Users;
using Life.Domain.Workspaces;

namespace Life.Application.Workspaces;

public sealed class CreateWorkspaceInvitationRequestValidator : AbstractValidator<CreateWorkspaceInvitationRequest>
{
    public CreateWorkspaceInvitationRequestValidator()
    {
        RuleFor(request => request.Email)
            .Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("El correo electrónico es obligatorio.")
            .MaximumLength(RegisterUserRequestValidator.EmailMaxLength)
            .WithMessage("El correo electrónico no tiene un formato válido.")
            .EmailAddress().WithMessage("El correo electrónico no tiene un formato válido.");
        RuleFor(request => request.Role)
            .Must(role => role is WorkspaceRole.Member or WorkspaceRole.Admin)
            .WithMessage("El rol debe ser Member o Admin.");
    }
}
