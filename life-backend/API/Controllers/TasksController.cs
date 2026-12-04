using Life.API.Authorization;
using Life.Application.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Life.API.Controllers;

[Route("api/v{version:apiVersion}/workspaces/{workspaceId:guid}/tasks")]
[Authorize(Policy = AuthorizationPolicies.WorkspaceMember)]
public class TasksController : ApiControllerBase
{
    [HttpGet]
    [ProducesResponseType<TaskPage>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TaskPage>> List(
        Guid workspaceId,
        [FromQuery] ListTasksRequest request,
        [FromServices] ListTasks listTasks,
        CancellationToken cancellationToken)
    {
        return Ok(await listTasks.ExecuteAsync(workspaceId, request, cancellationToken));
    }

    [HttpGet("{taskId:guid}")]
    [ProducesResponseType<TaskResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TaskResponse>> Get(
        Guid workspaceId,
        Guid taskId,
        [FromServices] GetTask getTask,
        CancellationToken cancellationToken)
    {
        var task = await getTask.ExecuteAsync(workspaceId, taskId, cancellationToken);

        return task is null ? NotFoundResource() : Ok(task);
    }

    [HttpPost]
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
            return NoSession();
        }

        var result = await createTask.ExecuteAsync(userId.Value, workspaceId, request, cancellationToken);

        return result.Outcome switch
        {
            CreateTaskOutcome.Created => StatusCode(StatusCodes.Status201Created, result.Task),
            CreateTaskOutcome.WorkspaceArchived => Problem(
                title: "El espacio de trabajo está archivado y no admite tareas nuevas.",
                statusCode: StatusCodes.Status409Conflict),
            _ => NotFoundResource(),
        };
    }

    [HttpPut("{taskId:guid}")]
    [ProducesResponseType<TaskResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<TaskResponse>> Update(
        Guid workspaceId,
        Guid taskId,
        [FromBody] UpdateTaskRequest request,
        [FromServices] UpdateTask updateTask,
        CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();

        if (userId is null)
        {
            return NoSession();
        }

        var result = await updateTask.ExecuteAsync(userId.Value, workspaceId, taskId, request, cancellationToken);

        return result.Outcome switch
        {
            TaskChangeOutcome.Succeeded => Ok(result.Task),
            TaskChangeOutcome.NotFound => NotFoundResource(),
            _ => ChangeConflict(result.Outcome),
        };
    }

    [HttpDelete("{taskId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult> Delete(
        Guid workspaceId,
        Guid taskId,
        [FromServices] DeleteTask deleteTask,
        CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();

        if (userId is null)
        {
            return NoSession();
        }

        var outcome = await deleteTask.ExecuteAsync(userId.Value, workspaceId, taskId, cancellationToken);

        return outcome switch
        {
            TaskChangeOutcome.Succeeded => NoContent(),
            TaskChangeOutcome.NotFound => NotFoundResource(),
            _ => ChangeConflict(outcome),
        };
    }

    private ObjectResult NoSession()
    {
        return Problem(
            title: "No hay una sesión válida.",
            statusCode: StatusCodes.Status401Unauthorized);
    }

    private ObjectResult NotFoundResource()
    {
        return Problem(
            title: "El recurso solicitado no existe.",
            statusCode: StatusCodes.Status404NotFound);
    }

    private ObjectResult ChangeConflict(TaskChangeOutcome outcome)
    {
        var title = outcome switch
        {
            TaskChangeOutcome.WorkspaceArchived =>
                "El espacio de trabajo está archivado y sus tareas no se pueden modificar.",
            TaskChangeOutcome.HasSubtasks =>
                "La tarea tiene subtareas. Elimine primero las subtareas.",
            _ => "La tarea fue modificada por otra operación. Recargue e intente de nuevo.",
        };

        return Problem(title: title, statusCode: StatusCodes.Status409Conflict);
    }
}
