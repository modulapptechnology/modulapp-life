using FluentValidation;
using Life.Application.Tasks;

namespace Life.Application.Agenda;

public sealed class CreateEventRequestValidator : AbstractValidator<CreateEventRequest>
{
    public const int TitleMaxLength = 300;

    public const int DescriptionMaxLength = 4000;

    public const int TimeZoneMaxLength = 100;

    public CreateEventRequestValidator()
    {
        RuleFor(request => request.Title)
            .Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("El título del evento es obligatorio.")
            .MaximumLength(TitleMaxLength)
            .WithMessage($"El título del evento no puede superar {TitleMaxLength} caracteres.");

        RuleFor(request => request.Description)
            .MaximumLength(DescriptionMaxLength)
            .WithMessage($"La descripción no puede superar {DescriptionMaxLength} caracteres.");

        RuleFor(request => request.StartAt)
            .NotNull().WithMessage("La fecha de inicio del evento es obligatoria.");

        RuleFor(request => request.EndAt)
            .Cascade(CascadeMode.Stop)
            .NotNull().WithMessage("La fecha de fin del evento es obligatoria.")
            .Must((request, endAt) => request.StartAt is null
                || TaskDates.ToUtc(endAt) >= TaskDates.ToUtc(request.StartAt))
            .WithMessage("La fecha de fin no puede ser anterior a la fecha de inicio.");

        RuleFor(request => request.TimeZone)
            .Cascade(CascadeMode.Stop)
            .MaximumLength(TimeZoneMaxLength)
            .WithMessage($"La zona horaria no puede superar {TimeZoneMaxLength} caracteres.")
            .Must(timeZone => TimeZoneInfo.TryFindSystemTimeZoneById(timeZone!, out _))
            .When(request => !string.IsNullOrWhiteSpace(request.TimeZone))
            .WithMessage("La zona horaria no es válida.");
    }
}
