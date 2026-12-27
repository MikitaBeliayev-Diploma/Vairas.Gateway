namespace Vairas.Gateway.Configuration;

public static class RateLimitingConfiguration
{
    /// <summary>
    /// The limits a route asks for by name: the anonymous operations of Authentication per address, every other
    /// operation per user (per address while the caller is unknown). The limit of an address over all routes is
    /// <see cref="IngressRateLimitMiddleware"/>.
    /// </summary>
    public static IServiceCollection AddIngressRateLimiting(this IServiceCollection services, GatewayOptions settings)
    {
        services.AddSingleton<IngressRateLimitMiddleware>();
        services.AddRateLimiter(options =>
        {
            options.AddPolicy(RoutePolicies.AuthenticationRateLimit, http =>
                RateLimitPartition.GetFixedWindowLimiter(http.ClientAddress(), _ =>
                    MinuteWindow(settings.AuthenticationRequestsPerMinute)
                )
            );
            options.AddPolicy(RoutePolicies.UserRateLimit, http =>
                RateLimitPartition.GetFixedWindowLimiter(
                    http.User.Identity?.IsAuthenticated == true
                        ? RoutePolicies.UserPartitionPrefix + http.User.FindFirstValue(SecurityConstants.SubjectClaim)
                        : RoutePolicies.AddressPartitionPrefix + http.ClientAddress(),
                    _ => MinuteWindow(settings.UserRequestsPerMinute)
                )
            );
            options.OnRejected = (context, _) => new ValueTask(RejectAsync(context.HttpContext, context.Lease));
        });
        return services;
    }

    public static FixedWindowRateLimiterOptions MinuteWindow(int limit)
    {
        return new()
        {
            PermitLimit = limit,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0,
            AutoReplenishment = true,
        };
    }

    /// <summary>Answers 429 and tells the client when the window ends.</summary>
    public static Task RejectAsync(HttpContext http, RateLimitLease lease)
    {
        var seconds = lease.TryGetMetadata(MetadataName.RetryAfter, out var retry)
            ? Math.Max(1, (int)Math.Ceiling(retry.TotalSeconds))
            : ApiConstants.DefaultRetryAfterSeconds;
        http.Response.Headers.RetryAfter = seconds.ToString(CultureInfo.InvariantCulture);
        return http.WriteProblemAsync(
            StatusCodes.Status429TooManyRequests,
            ApiErrorCodes.RateLimited,
            ApiConstants.RateLimitedTitle
        );
    }
}
