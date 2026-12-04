using FluentValidation;

namespace Life.Application.Tasks;

public sealed class UpdateTaskRequestValidator : AbstractValidator<UpdateTaskRequest>
{
    public UpdateTaskRequestValidator()
    {
        RuleFor(request => request.Title)
            .Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("El título de la tarea es obligatorio.")
            .MaximumLength(CreateTaskRequestValidator.TitleMaxLength)
            .WithMessage(
                $"El título de la tarea no puede superar {CreateTaskRequestValidator.TitleMaxLength} caracteres.");

        RuleFor(request => request.Description)
            .MaximumLength(CreateTaskRequestValidator.DescriptionMaxLength)
            .WithMessage(
                $"La descripción no puede superar {CreateTaskRequestValidator.DescriptionMaxLength} caracteres.");

        RuleFor(request => request.Priority)
            .IsInEnum()
            .WithMessage("La prioridad de la tarea no es válida.");

        RuleFor(request => request.DueAt)
            .GreaterThanOrEqualTo(request => request.PlannedAt)
            .When(request => request.DueAt is not null && request.PlannedAt is not null)
            .WithMessage("La fecha de vencimiento no puede ser anterior a la fecha de planificación.");

        RuleFor(request => request.RowVersion)
            .NotEmpty().WithMessage("La versión de la tarea es obligatoria.");
    }
}
