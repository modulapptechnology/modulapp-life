using Life.Application.Audit;

namespace Life.API.Auditing;

public sealed class CorrelationIdMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context, ICorrelationIdAccessor correlationIdAccessor)
    {
        var correlationId = correlationIdAccessor.CorrelationId;

        if (correlationId is not null)
        {
            // OnStarting survives the handlers that clear the headers when they rewrite a failed response.
            context.Response.OnStarting(() =>
            {
                context.Response.Headers[HttpCorrelationIdAccessor.HeaderName] = correlationId;

                return Task.CompletedTask;
            });
        }

        await next(context);
    }
}
