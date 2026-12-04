using FluentValidation;

namespace Life.Application.Audit;

public sealed class ListAuditEventsRequestValidator : AbstractValidator<ListAuditEventsRequest>
{
    public const int DefaultPageSize = 50;

    public const int MaxPageSize = 100;

    public ListAuditEventsRequestValidator()
    {
        RuleFor(request => request.Action)
            .IsInEnum()
            .When(request => request.Action is not null)
            .WithMessage("La acción de auditoría no es válida.");

        RuleFor(request => request.Outcome)
            .IsInEnum()
            .When(request => request.Outcome is not null)
            .WithMessage("El resultado de auditoría no es válido.");

        RuleFor(request => request.Page)
            .GreaterThanOrEqualTo(1)
            .When(request => request.Page is not null)
            .WithMessage("La página debe ser 1 o mayor.");

        RuleFor(request => request.PageSize)
            .InclusiveBetween(1, MaxPageSize)
            .When(request => request.PageSize is not null)
            .WithMessage($"El tamaño de página debe estar entre 1 y {MaxPageSize}.");

        RuleFor(request => request.To)
            .GreaterThanOrEqualTo(request => request.From)
            .When(request => request.From is not null && request.To is not null)
            .WithMessage("El fin del rango de fechas no puede ser anterior a su inicio.");
    }
}
