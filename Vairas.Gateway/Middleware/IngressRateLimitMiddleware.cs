namespace Vairas.Gateway.Middleware;

/// <summary>
/// Limits the requests of one address per minute before anything else is done for the request. Health probes are
/// not counted, and neither are the platform's own workloads: they relay the requests of many users, which the
/// policy of the route limits per user instead.
/// </summary>
public sealed class IngressRateLimitMiddleware(GatewayOptions settings) : IMiddleware, IDisposable
{
    private readonly HashSet<IPAddress> workloads = settings
        .WorkloadAddresses.Select(IPAddress.Parse)
        .Select(Unmapped)
        .ToHashSet();
    private readonly PartitionedRateLimiter<HttpContext> limiter = PartitionedRateLimiter.Create<HttpContext, string>(
        http =>
            RateLimitPartition.GetFixedWindowLimiter(http.ClientAddress(), _ =>
                RateLimitingConfiguration.MinuteWindow(settings.IpRequestsPerMinute)
            )
    );

    public async Task InvokeAsync(HttpContext http, RequestDelegate next)
    {
        if (http.GetEndpoint()?.Metadata.GetMetadata<HealthEndpoint>() is not null || IsWorkload(http))
        {
            await next(http);
            return;
        }

        using var lease = await limiter.AcquireAsync(http, cancellationToken: http.RequestAborted);
        if (!lease.IsAcquired)
        {
            await RateLimitingConfiguration.RejectAsync(http, lease);
            return;
        }
        await next(http);
    }

    public void Dispose()
    {
        limiter.Dispose();
    }

    private bool IsWorkload(HttpContext http)
    {
        return workloads.Contains(http.Connection.RemoteIpAddress is { } address ? Unmapped(address) : IPAddress.None);
    }

    private static IPAddress Unmapped(IPAddress address)
    {
        return address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address;
    }
}
