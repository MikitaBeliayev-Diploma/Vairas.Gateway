namespace Vairas.Gateway;

/// <summary>
/// Composition root. Tests build the same host through <see cref="Build"/> and may adjust the builder first.
/// </summary>
public static class GatewayApplication
{
    public static WebApplication Build(string[] args, Action<WebApplicationBuilder>? configure = null)
    {
        var builder = WebApplication.CreateBuilder(
            new WebApplicationOptions { Args = args, ContentRootPath = AppContext.BaseDirectory }
        );
        builder.Configuration.AddGatewayConfigurationSources(args);
        configure?.Invoke(builder);
        var (settings, routes) = OptionsConfiguration.BindAndValidate(builder.Configuration, builder.Environment);

        builder.WebHost.AddHardenedKestrel();
        builder.Logging.AddJsonLogging();
        builder.Services.AddApi(settings, routes, builder.Configuration);

        var app = builder.Build();
        app.UseTrustedProxies(settings);
        app.UseMiddleware<RequestBoundaryMiddleware>();
        app.UseRouting();
        app.UseCors(RoutePolicies.BrowserCors);
        app.UseMiddleware<IngressRateLimitMiddleware>();
        // The limit per user and the delegation policy both read the token, so the caller is authenticated first.
        app.UseMiddleware<RouteAuthenticationMiddleware>();
        app.UseMiddleware<ReadPreviewDelegationMiddleware>();
        app.UseRateLimiter();
        app.UseAuthorization();
        app.UseRequestTimeouts();
        app.UseMiddleware<RequestLimitsMiddleware>();
        app.MapServiceHealthChecks();
        app.MapReverseProxy().RequireCors(RoutePolicies.BrowserCors);
        app.MapOpenApiDocument();
        return app;
    }
}
