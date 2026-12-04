using Life.API.Logging;
using Life.Application.Audit;
using Microsoft.AspNetCore.Http;

namespace Life.API.Tests.Logging;

public class RequestLogScopeMiddlewareTests
{
    private sealed class FixedCorrelationIdAccessor(string? correlationId) : ICorrelationIdAccessor
    {
        public string? CorrelationId { get; } = correlationId;
    }

    private static DefaultHttpContext CreateContext(string method, string path, string query = "")
    {
        var context = new DefaultHttpContext();
        context.Request.Method = method;
        context.Request.Path = path;
        context.Request.QueryString = new QueryString(query);

        return context;
    }

    [Fact]
    public async Task InvokeAsync_WithRequest_OpensScopeWithCorrelationIdMethodAndPath()
    {
        var logger = new ScopeCapturingLogger<RequestLogScopeMiddleware>();
        var middleware = new RequestLogScopeMiddleware(_ => Task.CompletedTask, logger);
        var context = CreateContext("POST", "/api/v1/auth/login");

        await middleware.InvokeAsync(context, new FixedCorrelationIdAccessor("abc-123"));

        Assert.Equal(
            [
                new KeyValuePair<string, object>("CorrelationId", "abc-123"),
                new KeyValuePair<string, object>("RequestMethod", "POST"),
                new KeyValuePair<string, object>("RequestPath", "/api/v1/auth/login"),
            ],
            logger.Scope);
    }

    [Fact]
    public async Task InvokeAsync_WithQueryString_DoesNotIncludeTheQueryInTheScope()
    {
        var logger = new ScopeCapturingLogger<RequestLogScopeMiddleware>();
        var middleware = new RequestLogScopeMiddleware(_ => Task.CompletedTask, logger);
        var context = CreateContext("GET", "/api/v1/auth/verify-email", "?token=secret-value");

        await middleware.InvokeAsync(context, new FixedCorrelationIdAccessor("abc-123"));

        Assert.DoesNotContain(logger.Scope!, property => property.Value.ToString()!.Contains("secret-value"));
    }

    [Fact]
    public async Task InvokeAsync_WithoutCorrelationId_UsesAnEmptyValue()
    {
        var logger = new ScopeCapturingLogger<RequestLogScopeMiddleware>();
        var middleware = new RequestLogScopeMiddleware(_ => Task.CompletedTask, logger);
        var context = CreateContext("GET", "/api/v1/house");

        await middleware.InvokeAsync(context, new FixedCorrelationIdAccessor(null));

        Assert.Equal(string.Empty, logger.Scope![0].Value);
    }

    [Fact]
    public async Task InvokeAsync_WhenTheNextMiddlewareThrows_ClosesTheScope()
    {
        var logger = new ScopeCapturingLogger<RequestLogScopeMiddleware>();
        var middleware = new RequestLogScopeMiddleware(
            _ => throw new InvalidOperationException("boom"),
            logger);
        var context = CreateContext("GET", "/api/v1/house");

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => middleware.InvokeAsync(context, new FixedCorrelationIdAccessor("abc-123")));

        Assert.True(logger.ScopeDisposed);
    }
}
