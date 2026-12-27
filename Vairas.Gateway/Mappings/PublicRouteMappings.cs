namespace Vairas.Gateway.Mappings;

public static class PublicRouteMappings
{
    /// <summary>
    /// The proxy route of a public operation with the policies its marks ask for: who may call it, which limit
    /// counts it, how long it may take and how large its body may be.
    /// </summary>
    public static RouteConfig ToRouteConfig(this PublicRoute route)
    {
        return new()
        {
            RouteId = route.Id,
            ClusterId = route.Service,
            Match = new RouteMatch { Path = route.Path, Methods = [route.Method] },
            AuthorizationPolicy = route.Anonymous ? RoutePolicies.Anonymous : route.Service,
            RateLimiterPolicy = RateLimitOf(route),
            TimeoutPolicy = TimeoutOf(route),
            MaxRequestBodySize = BodyLimitOf(route),
        };
    }

    /// <summary>The discovery documents are anonymous and not limited beyond the limit of the address.</summary>
    private static string? RateLimitOf(PublicRoute route)
    {
        if (!route.Anonymous)
        {
            return RoutePolicies.UserRateLimit;
        }

        return route.Path.StartsWith(ApiConstants.ApiPathPrefix, StringComparison.Ordinal)
            ? RoutePolicies.AuthenticationRateLimit
            : null;
    }

    private static string TimeoutOf(PublicRoute route)
    {
        if (route.FileTransfer)
        {
            return RoutePolicies.FileTimeout;
        }

        var isChatMessage =
            route.Service == IntegrationConstants.Chat
            && route.Method == HttpMethods.Post
            && route.Path.EndsWith(IntegrationConstants.ChatMessagesPathSuffix, StringComparison.Ordinal);
        return isChatMessage ? RoutePolicies.ChatTimeout : RoutePolicies.ApiTimeout;
    }

    private static long? BodyLimitOf(PublicRoute route)
    {
        if (route.Upload)
        {
            return IntegrationConstants.UploadBodyLimit;
        }

        return route.Service == IntegrationConstants.Chat ? IntegrationConstants.ChatBodyLimit : null;
    }
}
