namespace Life.Application.Sync;

public interface ISyncHorizon
{
    Task<long> ReadAsync(CancellationToken cancellationToken = default);
}
