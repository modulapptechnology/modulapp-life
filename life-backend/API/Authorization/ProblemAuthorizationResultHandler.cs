using Life.Application.Audit;
using Life.Application.Common;
using Life.Domain.Audit;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;

namespace Life.API.Authorization;

public sealed class ProblemAuthorizationResultHandler : IAuthorizationMiddlewareResultHandler
{
    private readonly AuthorizationMiddlewareResultHandler _default = new();

    public async Task HandleAsync(
        RequestDelegate next,
        HttpContext context,
        AuthorizationPolicy policy,
        PolicyAuthorizationResult authorizeResult)
    {
        if (authorizeResult.Succeeded)
        {
            await _default.HandleAsync(next, context, policy, authorizeResult);
            return;
        }

        if (authorizeResult.Challenged)
        {
            await _default.HandleAsync(next, context, policy, authorizeResult);
            await WriteProblemAsync(context, StatusCodes.Status401Unauthorized, "Se requiere una sesión válida.");
        }
        else if (IsHidden(authorizeResult))
        {
            await WriteProblemAsync(context, StatusCodes.Status404NotFound, "El recurso solicitado no existe.");
        }
        else
        {
            await _default.HandleAsync(next, context, policy, authorizeResult);
            await RecordDeniedAccessAsync(context);
            await WriteProblemAsync(
                context,
                StatusCodes.Status403Forbidden,
                "No tiene permisos para realizar esta operación.");
        }
    }

    private static bool IsHidden(PolicyAuthorizationResult authorizeResult)
    {
        return authorizeResult.AuthorizationFailure?.FailureReasons.Any(reason =>
            reason.Message == AuthorizationFailureReasons.ResourceHidden) ?? false;
    }

    private static async Task RecordDeniedAccessAsync(HttpContext context)
    {
        var userId = context.User.GetUserId();
        var routeValue = context.Request.RouteValues[AuthorizationPolicies.WorkspaceRouteKey]?.ToString();

        if (userId is null || !Guid.TryParse(routeValue, out var workspaceId))
        {
            return;
        }

        try
        {
            var audit = context.RequestServices.GetRequiredService<IAuditLog>();
            var unitOfWork = context.RequestServices.GetRequiredService<IUnitOfWork>();

            await unitOfWork.ExecuteInTransactionAsync(
                _ =>
                {
                    audit.Record(new AuditEntry(
                        AuditAction.AccessDenied,
                        AuditResourceType.Workspace,
                        workspaceId,
                        userId,
                        workspaceId,
                        AuditOutcome.Denied));

                    return Task.CompletedTask;
                },
                context.RequestAborted);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            context.RequestServices.GetRequiredService<ILogger<ProblemAuthorizationResultHandler>>()
                .LogError(exception, "The denied access to workspace {WorkspaceId} could not be audited.", workspaceId);
        }
    }

    private static Task WriteProblemAsync(HttpContext context, int statusCode, string title)
    {
        return Results.Problem(title: title, statusCode: statusCode).ExecuteAsync(context);
    }
}
