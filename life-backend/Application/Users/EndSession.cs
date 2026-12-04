using Life.Application.Audit;
using Life.Application.Common;
using Life.Domain.Audit;

namespace Life.Application.Users;

public sealed class EndSession(
    IRefreshTokenRepository refreshTokens,
    IVerificationTokenService tokenService,
    IUnitOfWork unitOfWork,
    IAuditLog audit,
    TimeProvider timeProvider)
{
    public async Task ExecuteAsync(string? refreshToken, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(refreshToken))
        {
            return;
        }

        var tokenHash = tokenService.Hash(refreshToken);

        await unitOfWork.ExecuteInTransactionAsync(
            async innerToken =>
            {
                var token = await refreshTokens.FindByHashAsync(tokenHash, innerToken);

                if (token is null)
                {
                    return true;
                }

                var now = timeProvider.GetUtcNow().UtcDateTime;
                var family = await refreshTokens.ListFamilyAsync(token.FamilyId, innerToken);

                foreach (var member in family)
                {
                    member.Revoke(now);
                }

                audit.Record(new AuditEntry(
                    AuditAction.SessionEnded,
                    AuditResourceType.Session,
                    token.FamilyId,
                    token.UserId,
                    null,
                    AuditOutcome.Succeeded));

                return true;
            },
            cancellationToken);
    }
}
