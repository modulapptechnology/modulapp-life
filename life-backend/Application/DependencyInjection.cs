using FluentValidation;
using Life.Application.Agenda;
using Life.Application.Audit;
using Life.Application.Sync;
using Life.Application.Tasks;
using Life.Application.Users;
using Life.Application.Workspaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Life.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly, includeInternalTypes: true);
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddScoped<RegisterUser>();
        services.TryAddScoped<VerifyEmail>();
        services.TryAddScoped<ResendVerificationCode>();
        services.TryAddScoped<RequestPasswordReset>();
        services.TryAddScoped<ResetPassword>();
        services.TryAddScoped<ChangePassword>();
        services.TryAddScoped<SessionIssuer>();
        services.TryAddScoped<LoginUser>();
        services.TryAddScoped<RefreshSession>();
        services.TryAddScoped<EndSession>();
        services.TryAddScoped<CreateWorkspace>();
        services.TryAddScoped<ListWorkspaces>();
        services.TryAddScoped<GetWorkspace>();
        services.TryAddScoped<UpdateWorkspace>();
        services.TryAddScoped<ArchiveWorkspace>();
        services.TryAddScoped<ListWorkspaceMembers>();
        services.TryAddScoped<ChangeMemberRole>();
        services.TryAddScoped<RemoveWorkspaceMember>();
        services.TryAddScoped<CreateWorkspaceInvitation>();
        services.TryAddScoped<ListWorkspaceInvitations>();
        services.TryAddScoped<RevokeWorkspaceInvitation>();
        services.TryAddScoped<AcceptWorkspaceInvitation>();
        services.TryAddScoped<DeclineWorkspaceInvitation>();
        services.TryAddScoped<CreateTask>();
        services.TryAddScoped<ListTasks>();
        services.TryAddScoped<GetTask>();
        services.TryAddScoped<UpdateTask>();
        services.TryAddScoped<DeleteTask>();
        services.TryAddScoped<CreateEvent>();
        services.TryAddScoped<SynchronizeChanges>();
        services.TryAddScoped<ListAuditEvents>();

        return services;
    }
}
