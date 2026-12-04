using Life.API.Authorization;
using Life.Application.Agenda;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Life.API.Controllers;

[Route("api/v{version:apiVersion}/workspaces/{workspaceId:guid}/events")]
[Authorize(Policy = AuthorizationPolicies.WorkspaceMember)]
public class EventsController : ApiControllerBase
{
    [HttpPost]
    [ProducesResponseType<CreateEventResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CreateEventResponse>> Create(
        Guid workspaceId,
        [FromBody] CreateEventRequest request,
        [FromServices] CreateEvent createEvent,
        CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();

        if (userId is null)
        {
            return Problem(
                title: "No hay una sesión válida.",
                statusCode: StatusCodes.Status401Unauthorized);
        }

        var result = await createEvent.ExecuteAsync(userId.Value, workspaceId, request, cancellationToken);

        return result.Outcome switch
        {
            CreateEventOutcome.Created => StatusCode(StatusCodes.Status201Created, result.Event),
            CreateEventOutcome.WorkspaceArchived => Problem(
                title: "El espacio de trabajo está archivado y no admite eventos nuevos.",
                statusCode: StatusCodes.Status409Conflict),
            _ => Problem(
                title: "El recurso solicitado no existe.",
                statusCode: StatusCodes.Status404NotFound),
        };
    }
}
