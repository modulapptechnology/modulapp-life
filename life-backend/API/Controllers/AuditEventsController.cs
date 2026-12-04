using Life.API.Authorization;
using Life.Application.Audit;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Life.API.Controllers;

[Route("api/v{version:apiVersion}/workspaces/{workspaceId:guid}/audit-events")]
[Authorize(Policy = AuthorizationPolicies.WorkspaceAdmin)]
public class AuditEventsController : ApiControllerBase
{
    [HttpGet]
    [ProducesResponseType<AuditEventPage>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AuditEventPage>> List(
        Guid workspaceId,
        [FromQuery] ListAuditEventsRequest request,
        [FromServices] ListAuditEvents listAuditEvents,
        CancellationToken cancellationToken)
    {
        return Ok(await listAuditEvents.ExecuteAsync(workspaceId, request, cancellationToken));
    }
}
