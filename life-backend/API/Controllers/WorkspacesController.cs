using Life.API.Authorization;
using Life.API.Extensions;
using Life.Application.Workspaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Life.API.Controllers;

public class WorkspacesController : ApiControllerBase
{
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<WorkspaceSummaryResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<IReadOnlyList<WorkspaceSummaryResponse>>> List(
        [FromServices] ListWorkspaces listWorkspaces,
        CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();

        if (userId is null)
        {
            return NoSession();
        }

        return Ok(await listWorkspaces.ExecuteAsync(userId.Value, cancellationToken));
    }

    [HttpGet("{workspaceId:guid}")]
    [Authorize(Policy = AuthorizationPolicies.WorkspaceMember)]
    [ProducesResponseType<WorkspaceSummaryResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<WorkspaceSummaryResponse>> Get(
        Guid workspaceId,
        [FromServices] GetWorkspace getWorkspace,
        CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();

        if (userId is null)
        {
            return NoSession();
        }

        var workspace = await getWorkspace.ExecuteAsync(userId.Value, workspaceId, cancellationToken);

        return workspace is null ? NotFoundWorkspace() : Ok(workspace);
    }

    [HttpPut("{workspaceId:guid}")]
    [Authorize(Policy = AuthorizationPolicies.WorkspaceAdmin)]
    [ProducesResponseType<WorkspaceSummaryResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<WorkspaceSummaryResponse>> Update(
        Guid workspaceId,
        [FromBody] UpdateWorkspaceRequest request,
        [FromServices] UpdateWorkspace updateWorkspace,
        CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();

        if (userId is null)
        {
            return NoSession();
        }

        var result = await updateWorkspace.ExecuteAsync(userId.Value, workspaceId, request, cancellationToken);

        return result.Outcome switch
        {
            WorkspaceChangeOutcome.Succeeded => Ok(result.Workspace),
            WorkspaceChangeOutcome.NotFound => NotFoundWorkspace(),
            WorkspaceChangeOutcome.Archived => Problem(
                title: "El espacio de trabajo está archivado y no se puede editar.",
                statusCode: StatusCodes.Status409Conflict),
            _ => VersionConflict(),
        };
    }

    [HttpPost("{workspaceId:guid}/archive")]
    [Authorize(Policy = AuthorizationPolicies.WorkspaceOwner)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult> Archive(
        Guid workspaceId,
        [FromServices] ArchiveWorkspace archiveWorkspace,
        CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();

        if (userId is null)
        {
            return NoSession();
        }

        var outcome = await archiveWorkspace.ExecuteAsync(userId.Value, workspaceId, cancellationToken);

        return outcome switch
        {
            WorkspaceChangeOutcome.Succeeded => NoContent(),
            WorkspaceChangeOutcome.NotFound => NotFoundWorkspace(),
            _ => VersionConflict(),
        };
    }

    [HttpGet("{workspaceId:guid}/members")]
    [Authorize(Policy = AuthorizationPolicies.WorkspaceMember)]
    [ProducesResponseType<IReadOnlyList<WorkspaceMemberSummary>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<WorkspaceMemberSummary>>> ListMembers(
        Guid workspaceId,
        [FromServices] ListWorkspaceMembers listMembers,
        CancellationToken cancellationToken)
    {
        return Ok(await listMembers.ExecuteAsync(workspaceId, cancellationToken));
    }

    [HttpPut("{workspaceId:guid}/members/{userId:guid}")]
    [Authorize(Policy = AuthorizationPolicies.WorkspaceAdmin)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult> ChangeMemberRole(
        Guid workspaceId,
        Guid userId,
        [FromBody] ChangeMemberRoleRequest request,
        [FromServices] ChangeMemberRole changeRole,
        CancellationToken cancellationToken)
    {
        var actorId = User.GetUserId();

        if (actorId is null)
        {
            return NoSession();
        }

        var outcome = await changeRole.ExecuteAsync(actorId.Value, workspaceId, userId, request, cancellationToken);

        return MemberChangeResult(outcome);
    }

    [HttpDelete("{workspaceId:guid}/members/{userId:guid}")]
    [Authorize(Policy = AuthorizationPolicies.WorkspaceAdmin)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult> RemoveMember(
        Guid workspaceId,
        Guid userId,
        [FromServices] RemoveWorkspaceMember removeMember,
        CancellationToken cancellationToken)
    {
        var actorId = User.GetUserId();

        if (actorId is null)
        {
            return NoSession();
        }

        var outcome = await removeMember.ExecuteAsync(actorId.Value, workspaceId, userId, cancellationToken);

        return MemberChangeResult(outcome);
    }

    [HttpPost("{workspaceId:guid}/invitations")]
    [Authorize(Policy = AuthorizationPolicies.WorkspaceAdmin)]
    [ProducesResponseType<WorkspaceInvitationSummary>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<WorkspaceInvitationSummary>> CreateInvitation(
        Guid workspaceId,
        [FromBody] CreateWorkspaceInvitationRequest request,
        [FromServices] CreateWorkspaceInvitation createInvitation,
        CancellationToken cancellationToken)
    {
        var actorId = User.GetUserId();

        if (actorId is null)
        {
            return NoSession();
        }

        var result = await createInvitation.ExecuteAsync(
            actorId.Value,
            workspaceId,
            request,
            Request.GetPreferredLocale(),
            cancellationToken);

        return result.Outcome == InvitationOutcome.Succeeded
            ? StatusCode(StatusCodes.Status201Created, result.Invitation)
            : InvitationProblem(result.Outcome);
    }

    [HttpGet("{workspaceId:guid}/invitations")]
    [Authorize(Policy = AuthorizationPolicies.WorkspaceAdmin)]
    [ProducesResponseType<IReadOnlyList<WorkspaceInvitationSummary>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<WorkspaceInvitationSummary>>> ListInvitations(
        Guid workspaceId,
        [FromServices] ListWorkspaceInvitations listInvitations,
        CancellationToken cancellationToken)
    {
        return Ok(await listInvitations.ExecuteAsync(workspaceId, cancellationToken));
    }

    [HttpDelete("{workspaceId:guid}/invitations/{invitationId:guid}")]
    [Authorize(Policy = AuthorizationPolicies.WorkspaceAdmin)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult> RevokeInvitation(
        Guid workspaceId,
        Guid invitationId,
        [FromServices] RevokeWorkspaceInvitation revokeInvitation,
        CancellationToken cancellationToken)
    {
        var actorId = User.GetUserId();

        if (actorId is null)
        {
            return NoSession();
        }

        var outcome = await revokeInvitation.ExecuteAsync(actorId.Value, workspaceId, invitationId, cancellationToken);

        return outcome == InvitationOutcome.Succeeded ? NoContent() : InvitationProblem(outcome);
    }

    [HttpPost]
    [ProducesResponseType<CreateWorkspaceResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CreateWorkspaceResponse>> Create(
        [FromBody] CreateWorkspaceRequest request,
        [FromServices] CreateWorkspace createWorkspace,
        CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();

        if (userId is null)
        {
            return NoSession();
        }

        var response = await createWorkspace.ExecuteAsync(userId.Value, request, cancellationToken);

        if (response is null)
        {
            return Problem(
                title: "Se alcanzó el límite de espacios de trabajo del plan.",
                statusCode: StatusCodes.Status409Conflict);
        }

        return StatusCode(StatusCodes.Status201Created, response);
    }

    private ObjectResult NoSession()
    {
        return Problem(
            title: "No hay una sesión válida.",
            statusCode: StatusCodes.Status401Unauthorized);
    }

    private ObjectResult NotFoundWorkspace()
    {
        return Problem(
            title: "El recurso solicitado no existe.",
            statusCode: StatusCodes.Status404NotFound);
    }

    private ActionResult MemberChangeResult(MemberChangeOutcome outcome)
    {
        return outcome switch
        {
            MemberChangeOutcome.Succeeded => NoContent(),
            MemberChangeOutcome.NotFound => NotFoundWorkspace(),
            MemberChangeOutcome.InsufficientRole => Problem(
                title: "No tiene permiso para modificar a este miembro.",
                statusCode: StatusCodes.Status403Forbidden),
            MemberChangeOutcome.OwnerProtected => Problem(
                title: "El propietario del espacio de trabajo no se puede eliminar ni degradar.",
                statusCode: StatusCodes.Status409Conflict),
            MemberChangeOutcome.SelfChange => Problem(
                title: "No puede modificar su propia pertenencia al espacio de trabajo.",
                statusCode: StatusCodes.Status409Conflict),
            _ => Problem(
                title: "El miembro fue modificado por otra operación. Recargue e intente de nuevo.",
                statusCode: StatusCodes.Status409Conflict),
        };
    }

    private ObjectResult VersionConflict()
    {
        return Problem(
            title: "El espacio de trabajo fue modificado por otra operación. Recargue e intente de nuevo.",
            statusCode: StatusCodes.Status409Conflict);
    }
}
