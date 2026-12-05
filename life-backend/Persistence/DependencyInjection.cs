using Life.Application.Agenda;
using Life.Application.Audit;
using Life.Application.Common;
using Life.Application.Sync;
using Life.Application.Tasks;
using Life.Application.Users;
using Life.Application.VersionHistory;
using Life.Application.Workspaces;
using Life.Persistence.Audit;
using Life.Persistence.Sync;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Life.Persistence;

public static class DependencyInjection
{
    public const string ConnectionStringName = "Default";

    public const int MaxRetryCount = 6;

    public static readonly TimeSpan MaxRetryDelay = TimeSpan.FromSeconds(30);

    public static IServiceCollection AddPersistence(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddDbContext<LifeDbContext>(options =>
        {
            var connectionString = configuration.GetConnectionString(ConnectionStringName)
                ?? throw new InvalidOperationException(
                    $"The connection string '{ConnectionStringName}' is not configured. "
                        + "Set it with user-secrets, appsettings.Development.local.json or the "
                        + $"ConnectionStrings__{ConnectionStringName} environment variable.");

            options.UseNpgsql(
                connectionString,
                postgres => postgres.EnableRetryOnFailure(
                    MaxRetryCount,
                    MaxRetryDelay,
                    errorCodesToAdd: null));
        });

        services.AddSingleton(BuildVersionHistoryOptions(configuration));
        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddScoped<IAuditLog, AuditLog>();
        services.AddScoped<IAuditEventRepository, AuditEventRepository>();
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IRefreshTokenRepository, RefreshTokenRepository>();
        services.AddScoped<IPasswordResetRepository, PasswordResetRepository>();
        services.AddScoped<IWorkspaceMembershipReader, WorkspaceMembershipReader>();
        services.AddScoped<IWorkspaceRepository, WorkspaceRepository>();
        services.AddScoped<IWorkspaceMemberRepository, WorkspaceMemberRepository>();
        services.AddScoped<IWorkspaceInvitationRepository, WorkspaceInvitationRepository>();
        services.AddScoped<ITaskRepository, TaskRepository>();
        services.AddScoped<IEventRepository, EventRepository>();
        services.AddScoped<ISyncOperationLog, SyncOperationLogRepository>();
        services.AddScoped<ISyncHorizon, SyncHorizonReader>();
        services.AddScoped<ISyncEntityHandler, WorkspaceSyncHandler>();

        return services;
    }

    private static VersionHistoryOptions BuildVersionHistoryOptions(IConfiguration configuration)
    {
        var key = $"{VersionHistoryOptions.SectionName}:{VersionHistoryOptions.RetentionDaysKey}";
        var value = configuration[key];

        if (value is null)
        {
            return new VersionHistoryOptions();
        }

        if (!int.TryParse(value, out var retentionDays) || retentionDays <= 0)
        {
            throw new InvalidOperationException(
                $"The setting '{key}' must be a positive number of days, but was '{value}'.");
        }

        return new VersionHistoryOptions(retentionDays);
    }
}
