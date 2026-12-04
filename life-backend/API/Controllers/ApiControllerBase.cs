using Asp.Versioning;
using Life.Application.Workspaces;
using Microsoft.AspNetCore.Mvc;

namespace Life.API.Controllers;

[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
public abstract class ApiControllerBase : ControllerBase
{
    protected ObjectResult InvitationProblem(InvitationOutcome outcome)
    {
        return outcome switch
        {
            InvitationOutcome.InsufficientRole => Problem(
                title: "No tiene permiso para gestionar una invitación con ese rol.",
                statusCode: StatusCodes.Status403Forbidden),
            InvitationOutcome.EmailMismatch => Problem(
                title: "La invitación no corresponde a su cuenta.",
                statusCode: StatusCodes.Status403Forbidden),
            InvitationOutcome.AlreadyMember => Problem(
                title: "El usuario ya es miembro del espacio de trabajo.",
                statusCode: StatusCodes.Status409Conflict),
            InvitationOutcome.WorkspaceArchived => Problem(
                title: "El espacio de trabajo está archivado y no admite invitaciones.",
                statusCode: StatusCodes.Status409Conflict),
            InvitationOutcome.InvitationUnavailable => Problem(
                title: "La invitación venció, ya fue utilizada o fue revocada.",
                statusCode: StatusCodes.Status409Conflict),
            _ => Problem(
                title: "El recurso solicitado no existe.",
                statusCode: StatusCodes.Status404NotFound),
        };
    }
}
