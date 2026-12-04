using System.Diagnostics;
using Life.Application.Audit;
using Life.Domain.Audit;

namespace Life.API.Auditing;

public sealed class HttpCorrelationIdAccessor(IHttpContextAccessor httpContextAccessor) : ICorrelationIdAccessor
{
    public const string HeaderName = "X-Correlation-Id";

    public string? CorrelationId
    {
        get
        {
            var http = httpContextAccessor.HttpContext;
            var supplied = http?.Request.Headers[HeaderName].FirstOrDefault();

            if (IsValid(supplied))
            {
                return supplied;
            }

            return Activity.Current?.TraceId.ToString() ?? http?.TraceIdentifier;
        }
    }

    private static bool IsValid(string? value)
    {
        return value is { Length: > 0 and <= AuditEvent.CorrelationIdMaxLength }
            && value.All(character => char.IsAsciiLetterOrDigit(character) || character is '-' or '_' or '.' or ':');
    }
}
