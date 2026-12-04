using FluentValidation;
using Life.API.Authorization;
using Life.API.Extensions;
using Life.Application.Users;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Life.API.Controllers;

public class AuthController(IConfiguration configuration) : ApiControllerBase
{
    [AllowAnonymous]
    [HttpPost("register")]
    [EnableRateLimiting(ApiServiceCollectionExtensions.RegistrationRateLimitPolicy)]
    [ProducesResponseType<RegisterUserResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<RegisterUserResponse>> Register(
        [FromBody] RegisterUserRequest request,
        [FromServices] RegisterUser registerUser,
        CancellationToken cancellationToken)
    {
        var response = await registerUser.ExecuteAsync(
            request,
            Request.GetPreferredLocale(),
            cancellationToken);

        if (response is null)
        {
            return Problem(
                title: "No se pudo completar el registro con los datos indicados.",
                statusCode: StatusCodes.Status409Conflict);
        }

        return StatusCode(StatusCodes.Status201Created, response);
    }

    [AllowAnonymous]
    [HttpPost("login")]
    [EnableRateLimiting(ApiServiceCollectionExtensions.LoginRateLimitPolicy)]
    [ProducesResponseType<LoginResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<LoginResponse>> Login(
        [FromBody] LoginRequest request,
        [FromServices] LoginUser loginUser,
        CancellationToken cancellationToken)
    {
        var ipAddress = HttpContext.Connection.RemoteIpAddress?.ToString();
        var response = await loginUser.ExecuteAsync(request, ipAddress, cancellationToken);

        if (response is null)
        {
            return Problem(
                title: "El correo electrónico o la contraseña no son correctos.",
                statusCode: StatusCodes.Status401Unauthorized);
        }

        return Ok(DeliverRefreshToken(response));
    }

    [AllowAnonymous]
    [HttpPost("refresh")]
    [EnableRateLimiting(ApiServiceCollectionExtensions.LoginRateLimitPolicy)]
    [ProducesResponseType<LoginResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<LoginResponse>> Refresh(
        [FromBody] RefreshBody? body,
        [FromServices] RefreshSession refreshSession,
        [FromServices] IValidator<RefreshSessionRequest> validator,
        CancellationToken cancellationToken)
    {
        var request = new RefreshSessionRequest(body?.RefreshToken ?? RefreshTokenCookie.Read(Request) ?? string.Empty);
        var validation = await validator.ValidateAsync(request, cancellationToken);

        if (!validation.IsValid)
        {
            foreach (var failure in validation.Errors)
            {
                ModelState.AddModelError(failure.PropertyName, failure.ErrorMessage);
            }

            return ValidationProblem(ModelState);
        }

        var response = await refreshSession.ExecuteAsync(request, cancellationToken);

        if (response is null)
        {
            if (RefreshTokenCookie.IsRequested(Request))
            {
                RefreshTokenCookie.Delete(HttpContext, configuration);
            }

            return Problem(
                title: "El token de renovación no es válido o ya venció.",
                statusCode: StatusCodes.Status401Unauthorized);
        }

        return Ok(DeliverRefreshToken(response));
    }

    [AllowAnonymous]
    [HttpPost("logout")]
    [EnableRateLimiting(ApiServiceCollectionExtensions.LoginRateLimitPolicy)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Logout(
        [FromBody] RefreshBody? body,
        [FromServices] EndSession endSession,
        CancellationToken cancellationToken)
    {
        await endSession.ExecuteAsync(body?.RefreshToken ?? RefreshTokenCookie.Read(Request), cancellationToken);
        RefreshTokenCookie.Delete(HttpContext, configuration);

        return NoContent();
    }

    private LoginResponse DeliverRefreshToken(LoginResponse response)
    {
        return RefreshTokenCookie.IsRequested(Request)
            ? RefreshTokenCookie.Write(HttpContext, response, configuration)
            : response;
    }

    [AllowAnonymous]
    [HttpPost("verify-email")]
    [EnableRateLimiting(ApiServiceCollectionExtensions.RegistrationRateLimitPolicy)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> VerifyEmail(
        [FromBody] VerifyEmailRequest request,
        [FromServices] VerifyEmail verifyEmail,
        CancellationToken cancellationToken)
    {
        var verified = await verifyEmail.ExecuteAsync(request, cancellationToken);

        if (!verified)
        {
            return Problem(
                title: "El código no es válido o ya venció.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        return NoContent();
    }

    [AllowAnonymous]
    [HttpPost("resend-verification-code")]
    [EnableRateLimiting(ApiServiceCollectionExtensions.RegistrationRateLimitPolicy)]
    [ProducesResponseType(StatusCodes.Status202Accepted)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> ResendVerificationCode(
        [FromBody] ResendVerificationCodeRequest request,
        [FromServices] ResendVerificationCode resendVerificationCode,
        CancellationToken cancellationToken)
    {
        await resendVerificationCode.ExecuteAsync(request, Request.GetPreferredLocale(), cancellationToken);

        return Accepted();
    }

    [AllowAnonymous]
    [HttpPost("forgot-password")]
    [EnableRateLimiting(ApiServiceCollectionExtensions.PasswordRecoveryRateLimitPolicy)]
    [ProducesResponseType(StatusCodes.Status202Accepted)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> ForgotPassword(
        [FromBody] RequestPasswordResetRequest request,
        [FromServices] RequestPasswordReset requestPasswordReset,
        CancellationToken cancellationToken)
    {
        await requestPasswordReset.ExecuteAsync(request, Request.GetPreferredLocale(), cancellationToken);

        return Accepted();
    }

    [AllowAnonymous]
    [HttpPost("reset-password")]
    [EnableRateLimiting(ApiServiceCollectionExtensions.PasswordRecoveryRateLimitPolicy)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> ResetPassword(
        [FromBody] ResetPasswordRequest request,
        [FromServices] ResetPassword resetPassword,
        CancellationToken cancellationToken)
    {
        var reset = await resetPassword.ExecuteAsync(request, cancellationToken);

        if (!reset)
        {
            return Problem(
                title: "El enlace de recuperación no es válido o ya venció.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        return NoContent();
    }

    [HttpPost("change-password")]
    [EnableRateLimiting(ApiServiceCollectionExtensions.PasswordChangeRateLimitPolicy)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> ChangePassword(
        [FromBody] ChangePasswordRequest request,
        [FromServices] ChangePassword changePassword,
        CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();

        if (userId is null)
        {
            return Problem(title: "La sesión no es válida.", statusCode: StatusCodes.Status401Unauthorized);
        }

        var outcome = await changePassword.ExecuteAsync(
            userId.Value,
            User.GetSessionId(),
            request,
            Request.GetPreferredLocale(),
            cancellationToken);

        return outcome switch
        {
            ChangePasswordOutcome.Changed => NoContent(),
            ChangePasswordOutcome.CurrentPasswordIncorrect => Problem(
                title: "La contraseña actual no es correcta.",
                statusCode: StatusCodes.Status400BadRequest),
            ChangePasswordOutcome.NewPasswordSameAsCurrent => Problem(
                title: "La nueva contraseña debe ser distinta de la actual.",
                statusCode: StatusCodes.Status400BadRequest),
            _ => Problem(title: "La sesión no es válida.", statusCode: StatusCodes.Status401Unauthorized),
        };
    }
}

public sealed record RefreshBody(string? RefreshToken);
