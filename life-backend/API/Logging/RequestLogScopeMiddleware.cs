using System.Collections;
using Life.Application.Audit;

namespace Life.API.Logging;

public sealed class RequestLogScopeMiddleware(
    RequestDelegate next,
    ILogger<RequestLogScopeMiddleware> logger)
{
    public const string CorrelationIdKey = "CorrelationId";

    public const string RequestMethodKey = "RequestMethod";

    public const string RequestPathKey = "RequestPath";

    public async Task InvokeAsync(HttpContext context, ICorrelationIdAccessor correlationIdAccessor)
    {
        // The query string is left out on purpose: it can carry one-time codes or tokens.
        var scope = new RequestLogScope(
        [
            new(CorrelationIdKey, correlationIdAccessor.CorrelationId ?? string.Empty),
            new(RequestMethodKey, context.Request.Method),
            new(RequestPathKey, context.Request.Path.Value ?? string.Empty),
        ]);

        using (logger.BeginScope(scope))
        {
            await next(context);
        }
    }

    private sealed class RequestLogScope(KeyValuePair<string, object>[] properties)
        : IReadOnlyList<KeyValuePair<string, object>>
    {
        public int Count => properties.Length;

        public KeyValuePair<string, object> this[int index] => properties[index];

        public IEnumerator<KeyValuePair<string, object>> GetEnumerator()
        {
            return ((IEnumerable<KeyValuePair<string, object>>)properties).GetEnumerator();
        }

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

        public override string ToString()
        {
            return string.Join(", ", properties.Select(property => $"{property.Key}={property.Value}"));
        }
    }
}
