namespace Vairas.Gateway.Middleware;

/// <summary>
/// Authenticates the caller with the scheme of the owner service of the route. It runs before the rate limiter,
/// which counts requests per user; authorization later reuses the cached outcome.
/// </summary>
public sealed class RouteAuthenticationMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext http)
    {
        var service = http.FindProxyRoute()?.ClusterId;
        if (service is not null && http.GetEndpoint()?.Metadata.GetMetadata<IAllowAnonymous>() is null)
        {
            var outcome = await http.AuthenticateAsync(service);
            if (outcome.Succeeded && outcome.Principal is not null)
            {
                http.User = outcome.Principal;
            }
        }
        await next(http);
    }
}
