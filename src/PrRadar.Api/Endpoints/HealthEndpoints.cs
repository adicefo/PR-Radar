using Microsoft.AspNetCore.Diagnostics.HealthChecks;

namespace PrRadar.Api.Endpoints;

public static class HealthEndpoints
{
    public static IEndpointRouteBuilder MapHealthEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapHealthChecks("/api/health", new HealthCheckOptions
        {
            ResponseWriter = async (context, report) =>
            {
                context.Response.ContentType = "application/json";
                await context.Response.WriteAsJsonAsync(new HealthResponse(
                    report.Status.ToString(),
                    report.Entries.ToDictionary(e => e.Key, e => e.Value.Status.ToString())));
            },
        });

        return app;
    }
}
