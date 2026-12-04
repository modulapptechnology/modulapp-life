namespace Life.Application.Agenda;

public sealed record CreateEventRequest(
    string Title,
    string? Description,
    DateTime? StartAt,
    DateTime? EndAt,
    string? TimeZone);
