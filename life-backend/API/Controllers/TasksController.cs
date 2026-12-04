using Life.API.Authorization;
using Life.Application.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Life.API.Controllers;

public class TasksController : ApiControllerBase
{
    [HttpPost("/api/v{version:apiVersion}/workspaces/{workspaceId:guid}/tasks")]
    [Authorize(Policy = AuthorizationPolicies.WorkspaceMember)]
    [ProducesResponseType<CreateTaskResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CreateTaskResponse>> Create(
        Guid workspaceId,
        [FromBody] CreateTaskRequest request,
        [FromServices] CreateTask createTask,
        CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();

        if (userId is null)
        {
            return Problem(
                title: "No hay una sesión válida.",
                statusCode: StatusCodes.Status401Unauthorized);
        }

        var result = await createTask.ExecuteAsync(userId.Value, workspaceId, request, cancellationToken);

        return result.Outcome switch
        {
            CreateTaskOutcome.Created => StatusCode(StatusCodes.Status201Created, result.Task),
            CreateTaskOutcome.WorkspaceArchived => Problem(
                title: "El espacio de trabajo está archivado y no admite tareas nuevas.",
                statusCode: StatusCodes.Status409Conflict),
            _ => Problem(
                title: "El recurso solicitado no existe.",
                statusCode: StatusCodes.Status404NotFound),
        };
    }
}
