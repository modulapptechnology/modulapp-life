namespace Life.Application.Audit;

public interface ICorrelationIdAccessor
{
    string? CorrelationId { get; }
}
