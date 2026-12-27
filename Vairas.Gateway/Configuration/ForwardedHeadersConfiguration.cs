namespace Vairas.Gateway.Configuration;

public static class ForwardedHeadersConfiguration
{
    /// <summary>
    /// Forwarded headers are trusted only from explicitly listed proxies; an empty list never means "trust every
    /// sender".
    /// </summary>
    public static IServiceCollection AddTrustedProxies(this IServiceCollection services, GatewayOptions settings)
    {
        if (settings.TrustedProxies.Length > 0)
        {
            services.Configure<ForwardedHeadersOptions>(options =>
            {
                options.ForwardedHeaders =
                    ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto | ForwardedHeaders.XForwardedHost;
                options.ForwardLimit = 1;
                options.KnownProxies.Clear();
                options.KnownIPNetworks.Clear();
                foreach (var proxy in settings.TrustedProxies)
                {
                    options.KnownProxies.Add(IPAddress.Parse(proxy));
                }

                foreach (var host in settings.ForwardedHosts)
                {
                    options.AllowedHosts.Add(host);
                }
            });
        }

        return services;
    }

    /// <summary>The headers are read only when a trusted proxy is configured.</summary>
    public static WebApplication UseTrustedProxies(this WebApplication app, GatewayOptions settings)
    {
        if (settings.TrustedProxies.Length > 0)
        {
            app.UseForwardedHeaders();
        }

        return app;
    }
}
