using System.Diagnostics;
using Life.Application.Audit;
using Life.Domain.Audit;

namespace Life.API.Auditing;

public sealed class HttpCorrelationIdAccessor(IHttpContextAccessor httpContextAccessor) : ICorrelationIdAccessor
{
    public const string HeaderName = "X-Correlation-Id";

    private const string _itemKey = "Life.CorrelationId";

    public string? CorrelationId
    {
        get
        {
            var http = httpContextAccessor.HttpContext;

            if (http is null)
            {
                return null;
            }

            // Resolved once per request so the logs, the audit and the response all share the same value.
            if (http.Items[_itemKey] is string resolved)
            {
                return resolved;
            }

            var supplied = http.Request.Headers[HeaderName].FirstOrDefault();
            var correlationId = IsValid(supplied)
                ? supplied
                : Activity.Current?.TraceId.ToString() ?? http.TraceIdentifier;
            http.Items[_itemKey] = correlationId;

            return correlationId;
        }
    }

    private static bool IsValid(string? value)
    {
        return value is { Length: > 0 and <= AuditEvent.CorrelationIdMaxLength }
            && value.All(character => char.IsAsciiLetterOrDigit(character) || character is '-' or '_' or '.' or ':');
    }
}
