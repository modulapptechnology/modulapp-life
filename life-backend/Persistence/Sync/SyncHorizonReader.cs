using Life.Application.Sync;
using Microsoft.EntityFrameworkCore;

namespace Life.Persistence.Sync;

public sealed class SyncHorizonReader(LifeDbContext context) : ISyncHorizon
{
    public const long WriteGuardKey = 7_000_214;

    public async Task<long> ReadAsync(CancellationToken cancellationToken = default)
    {
        var strategy = context.Database.CreateExecutionStrategy();

        return await strategy.ExecuteAsync(
            async token =>
            {
                await using var transaction = await context.Database.BeginTransactionAsync(token);
                await context.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock({WriteGuardKey})", token);
                var lastVersion = await context.Database
                    .SqlQuery<long>(
                        $"""
                        SELECT CASE WHEN is_called THEN last_value ELSE 0 END AS "Value"
                        FROM "SyncVersionSequence"
                        """)
                    .SingleAsync(token);
                await transaction.CommitAsync(token);

                return lastVersion;
            },
            cancellationToken);
    }
}
