namespace Vairas.Gateway.Configuration;

public static class HealthChecksConfiguration
{
    /// <summary>
    /// The Gateway keeps no state and validates its configuration before it starts, so a process that answers is
    /// both alive and ready. Probes need no token and are not rate limited.
    /// </summary>
    public static WebApplication MapServiceHealthChecks(this WebApplication app)
    {
        foreach (var probe in new[] { "live", "ready" })
        {
            app.MapGet($"{ApiConstants.HealthPathPrefix}/{probe}", () =>
                    TypedResults.Ok(new HealthResponse(HealthResponse.Healthy))
                )
                .WithMetadata(new HealthEndpoint())
                .AllowAnonymous();
        }
        return app;
    }
}
