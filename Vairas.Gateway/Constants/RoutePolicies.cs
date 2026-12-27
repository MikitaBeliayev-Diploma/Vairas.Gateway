namespace Vairas.Gateway.Constants;

/// <summary>
/// Names of the policies a public route is given. The authorization policy of a route that needs a user is named
/// after its owner service and is not listed here.
/// </summary>
public static class RoutePolicies
{
    /// <summary>The name the reverse proxy reserves for a route without authorization.</summary>
    public const string Anonymous = "Anonymous";

    public const string BrowserCors = "browser";

    public const string AuthenticationRateLimit = "authentication";
    public const string UserRateLimit = "user";
    public const string UserPartitionPrefix = "user:";
    public const string AddressPartitionPrefix = "ip:";

    public const string ApiTimeout = "api";
    public const string FileTimeout = "files";
    public const string ChatTimeout = "chat";
}
