using FluentValidation;

namespace Life.Application.Tasks;

public sealed class ListTasksRequestValidator : AbstractValidator<ListTasksRequest>
{
    public const int DefaultPageSize = 50;

    public const int MaxPageSize = 100;

    public ListTasksRequestValidator()
    {
        RuleFor(request => request.Status)
            .IsInEnum()
            .When(request => request.Status is not null)
            .WithMessage("El estado de la tarea no es válido.");

        RuleFor(request => request.Priority)
            .IsInEnum()
            .When(request => request.Priority is not null)
            .WithMessage("La prioridad de la tarea no es válida.");

        RuleFor(request => request.Page)
            .GreaterThanOrEqualTo(1)
            .When(request => request.Page is not null)
            .WithMessage("La página debe ser 1 o mayor.");

        RuleFor(request => request.PageSize)
            .InclusiveBetween(1, MaxPageSize)
            .When(request => request.PageSize is not null)
            .WithMessage($"El tamaño de página debe estar entre 1 y {MaxPageSize}.");

        RuleFor(request => request.PlannedTo)
            .GreaterThanOrEqualTo(request => request.PlannedFrom)
            .When(request => request.PlannedFrom is not null && request.PlannedTo is not null)
            .WithMessage("El fin del rango de planificación no puede ser anterior a su inicio.");

        RuleFor(request => request.DueTo)
            .GreaterThanOrEqualTo(request => request.DueFrom)
            .When(request => request.DueFrom is not null && request.DueTo is not null)
            .WithMessage("El fin del rango de vencimiento no puede ser anterior a su inicio.");
    }
}
