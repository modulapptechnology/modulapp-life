using Life.API.Auditing;
using Life.API.Logging;
using Npgsql;

namespace Life.API.Extensions;

public static class ApiApplicationBuilderExtensions
{
    public static WebApplication UseApiPipeline(this WebApplication app)
    {
        app.UseMiddleware<CorrelationIdMiddleware>();

        if (app.Environment.IsDevelopment())
        {
            app.MapOpenApi().AllowAnonymous();
            app.UseSwaggerUI(options => options.SwaggerEndpoint("/openapi/v1.json", "LIFE API v1"));

            app.MapGet("/house/database", async (IConfiguration configuration) =>
            {
                await using var connection = new NpgsqlConnection(
                    configuration.GetConnectionString("Default"));
                await connection.OpenAsync();
                return Results.Ok(new { database = connection.Database, status = "connected" });
            });
        }

        app.UseMiddleware<RequestLogScopeMiddleware>();

        if (!app.Environment.IsDevelopment())
        {
            app.UseExceptionHandler();
        }

        app.UseHttpsRedirection();
        app.UseCors(ApiServiceCollectionExtensions.CorsPolicyName);
        app.UseAuthentication();
        app.UseRateLimiter();
        app.UseAuthorization();
        app.MapControllers();

        return app;
    }
}
