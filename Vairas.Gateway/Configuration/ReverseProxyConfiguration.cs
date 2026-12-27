namespace Vairas.Gateway.Configuration;

public static class ReverseProxyConfiguration
{
    /// <summary>One proxy route per public operation and one cluster per owner service, fixed at startup.</summary>
    public static IServiceCollection AddPublicReverseProxy(
        this IServiceCollection services,
        GatewayOptions settings,
        PublicRoute[] routes
    )
    {
        services
            .AddReverseProxy()
            .LoadFromMemory(
                [.. routes.Select(route => route.ToRouteConfig())],
                [.. settings.Services.Select(service => service.Value.ToClusterConfig(service.Key))]
            )
            .AddTransforms(transform =>
                transform.AddResponseTransform(context =>
                {
                    // The browser sees one CORS policy even if an owner also supports direct access.
                    foreach (var header in ApiConstants.OwnerCorsHeaders)
                    {
                        context.HttpContext.Response.Headers.Remove(header);
                    }

                    return ValueTask.CompletedTask;
                })
            );
        return services;
    }
}
