namespace Vairas.Gateway.Configuration;

public static class RequestTimeoutsConfiguration
{
    /// <summary>The deadlines a route asks for by name: ordinary calls, file transfers and chat messages.</summary>
    public static IServiceCollection AddRouteTimeouts(this IServiceCollection services, GatewayOptions settings)
    {
        services.AddRequestTimeouts(options =>
        {
            foreach (
                var (name, seconds) in new[]
                {
                    (RoutePolicies.ApiTimeout, settings.ApiTimeoutSeconds),
                    (RoutePolicies.FileTimeout, settings.FileTimeoutSeconds),
                    (RoutePolicies.ChatTimeout, IntegrationConstants.ChatTimeoutSeconds),
                }
            )
            {
                options.AddPolicy(
                    name,
                    new RequestTimeoutPolicy
                    {
                        Timeout = TimeSpan.FromSeconds(seconds),
                        TimeoutStatusCode = StatusCodes.Status504GatewayTimeout,
                        WriteTimeoutResponse = http =>
                            http.WriteProblemAsync(
                                StatusCodes.Status504GatewayTimeout,
                                ApiErrorCodes.UpstreamTimeout,
                                ApiConstants.UpstreamTimeoutTitle
                            ),
                    }
                );
            }
        });
        return services;
    }
}
