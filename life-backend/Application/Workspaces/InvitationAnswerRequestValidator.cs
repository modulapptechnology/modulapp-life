using FluentValidation;

namespace Life.Application.Workspaces;

public sealed class InvitationAnswerRequestValidator : AbstractValidator<InvitationAnswerRequest>
{
    public const int TokenMaxLength = 128;

    public InvitationAnswerRequestValidator()
    {
        RuleFor(request => request.Token)
            .Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("El token de la invitación es obligatorio.")
            .MaximumLength(TokenMaxLength).WithMessage("El token de la invitación no es válido.");
    }
}
