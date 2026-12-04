using FluentValidation;

namespace Life.Application.Tasks;

public sealed class CreateTaskRequestValidator : AbstractValidator<CreateTaskRequest>
{
    public const int TitleMaxLength = 300;

    public const int DescriptionMaxLength = 4000;

    public CreateTaskRequestValidator()
    {
        RuleFor(request => request.Title)
            .Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("El título de la tarea es obligatorio.")
            .MaximumLength(TitleMaxLength)
            .WithMessage($"El título de la tarea no puede superar {TitleMaxLength} caracteres.");

        RuleFor(request => request.Description)
            .MaximumLength(DescriptionMaxLength)
            .WithMessage($"La descripción no puede superar {DescriptionMaxLength} caracteres.");

        RuleFor(request => request.Priority)
            .IsInEnum()
            .When(request => request.Priority is not null)
            .WithMessage("La prioridad de la tarea no es válida.");

        RuleFor(request => request.DueAt)
            .GreaterThanOrEqualTo(request => request.PlannedAt)
            .When(request => request.DueAt is not null && request.PlannedAt is not null)
            .WithMessage("La fecha de vencimiento no puede ser anterior a la fecha de planificación.");
    }
}
