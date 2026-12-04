using System.Globalization;
using Life.Application.Common;
using Life.Application.Email;
using Life.Domain.Users;
using Microsoft.Extensions.Logging;

namespace Life.Application.Users;

public sealed class ResendVerificationCode(
    IUserRepository users,
    IVerificationTokenService tokenService,
    IEmailSender emailSender,
    IUnitOfWork unitOfWork,
    EmailVerificationOptions options,
    TimeProvider timeProvider,
    ILogger<ResendVerificationCode> logger)
{
    public async Task ExecuteAsync(
        ResendVerificationCodeRequest request,
        string? locale = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var user = await users.FindByEmailAsync(request.Email.Trim(), cancellationToken);

        if (user is null || user.Status == UserStatus.Blocked || user.EmailVerifiedAt is not null)
        {
            return;
        }

        var token = tokenService.CreateCode();

        await unitOfWork.ExecuteInTransactionAsync(
            innerToken =>
            {
                users.AddVerificationToken(new EmailVerificationToken
                {
                    UserId = user.Id,
                    TokenHash = token.Hash,
                    ExpiresAt = timeProvider.GetUtcNow().UtcDateTime.Add(options.TokenLifetime),
                });

                return Task.FromResult(true);
            },
            cancellationToken);

        await SendEmailAsync(user, token, locale, cancellationToken);
    }

    private async Task SendEmailAsync(
        User user,
        VerificationToken token,
        string? locale,
        CancellationToken cancellationToken)
    {
        try
        {
            var minutes = (int)Math.Ceiling(options.TokenLifetime.TotalMinutes);
            var values = new Dictionary<string, string>
            {
                [EmailValueKeys.Code] = token.Value,
                [EmailValueKeys.Minutes] = minutes.ToString(CultureInfo.InvariantCulture),
            };

            await emailSender.SendAsync(
                new EmailMessage(user.Email, EmailTemplate.EmailVerification, values, user.Locale ?? locale),
                cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(exception, "The verification email for user {UserId} could not be sent.", user.Id);
        }
    }
}
