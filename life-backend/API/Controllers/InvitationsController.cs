using Life.API.Authorization;
using Life.Application.Workspaces;
using Microsoft.AspNetCore.Mvc;

namespace Life.API.Controllers;

public class InvitationsController : ApiControllerBase
{
    [HttpPost("accept")]
    [ProducesResponseType<AcceptWorkspaceInvitationResult>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AcceptWorkspaceInvitationResult>> Accept(
        [FromBody] InvitationAnswerRequest request,
        [FromServices] AcceptWorkspaceInvitation acceptInvitation,
        CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();

        if (userId is null)
        {
            return Problem(
                title: "No hay una sesión válida.",
                statusCode: StatusCodes.Status401Unauthorized);
        }

        var result = await acceptInvitation.ExecuteAsync(userId.Value, request, cancellationToken);

        return result.Outcome == InvitationOutcome.Succeeded ? Ok(result) : InvitationProblem(result.Outcome);
    }

    [HttpPost("decline")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult> Decline(
        [FromBody] InvitationAnswerRequest request,
        [FromServices] DeclineWorkspaceInvitation declineInvitation,
        CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();

        if (userId is null)
        {
            return Problem(
                title: "No hay una sesión válida.",
                statusCode: StatusCodes.Status401Unauthorized);
        }

        var outcome = await declineInvitation.ExecuteAsync(userId.Value, request, cancellationToken);

        return outcome == InvitationOutcome.Succeeded ? NoContent() : InvitationProblem(outcome);
    }
}
