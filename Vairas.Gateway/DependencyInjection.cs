namespace Vairas.Gateway;

public static class DependencyInjection
{
    /// <summary>
    /// Registers everything the Gateway host needs: its settings, one bearer scheme per owner service, the rate
    /// limits, the deadlines, CORS, the trusted proxies, the reverse proxy, the OpenAPI document and telemetry. Each
    /// concern keeps its own <c>*Configuration</c> class.
    /// </summary>
    public static IServiceCollection AddApi(
        this IServiceCollection services,
        GatewayOptions settings,
        PublicRoute[] routes,
        IConfiguration configuration
    )
    {
        return services
            .AddGatewayOptions(settings)
            .AddGatewayAuthentication(settings)
            .AddIngressRateLimiting(settings)
            .AddRouteTimeouts(settings)
            .AddBrowserCors(settings)
            .AddTrustedProxies(settings)
            .AddPublicReverseProxy(settings, routes)
            .AddOpenApiDocument()
            .AddServiceTelemetry(configuration);
    }
}
