namespace Vairas.Gateway.Configuration;

public static class CorsConfiguration
{
    /// <summary>The one CORS policy of the platform: the configured browser origins, with credentials.</summary>
    public static IServiceCollection AddBrowserCors(this IServiceCollection services, GatewayOptions settings)
    {
        services.AddCors(options => options.AddPolicy(RoutePolicies.BrowserCors, policy =>
            {
                if (settings.BrowserOrigins.Length > 0)
                {
                    policy
                        .WithOrigins(settings.BrowserOrigins)
                        .WithMethods([.. ApiConstants.RouteMethods, ApiConstants.PreflightMethod])
                        .WithHeaders(
                            ApiConstants.AuthorizationHeader,
                            ApiConstants.ContentTypeHeader,
                            ApiConstants.IdempotencyKeyHeader,
                            ApiConstants.CorrelationHeader
                        )
                        .WithExposedHeaders(
                            ApiConstants.ContentDispositionHeader,
                            ApiConstants.LocationHeader,
                            ApiConstants.RetryAfterHeader,
                            ApiConstants.CorrelationHeader,
                            ApiConstants.ChallengeHeader
                        )
                        .AllowCredentials();
                }
            }));
        return services;
    }
}
