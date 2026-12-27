namespace Vairas.Gateway.Configuration.Options;

/// <summary>
/// Refuses to start the Gateway with settings or a route table that would open something by accident: a cleartext
/// issuer or owner, an unknown service, an unbounded limit, a wildcard proxy or origin, an ambiguous route, or a
/// route whose anonymous or file-transfer mark is not one of the few fixed ones.
/// </summary>
public static partial class GatewayOptionsValidator
{
    private const int MaxTimeoutSeconds = 600;
    private const int MaxRequestsPerMinute = 100000;

    public static void Validate(GatewayOptions options, IReadOnlyList<PublicRoute> routes, IHostEnvironment environment)
    {
        ValidateIssuer(options);
        ValidateServices(options, environment);
        ValidateLimits(options);
        ValidateProxies(options);
        ValidateBrowserOrigins(options, environment);
        ValidateRouteTable(routes);
        foreach (var route in routes)
        {
            ValidateRoute(route, options);
        }
    }

    private static void ValidateIssuer(GatewayOptions options)
    {
        if (!IsHttps(options.Issuer) || options.Issuer.EndsWith('/') || !IsHttps(options.MetadataAddress))
        {
            throw new InvalidOperationException("An HTTPS issuer and metadata address are required.");
        }
    }

    private static void ValidateServices(GatewayOptions options, IHostEnvironment environment)
    {
        if (!options.Services.Keys.Order().SequenceEqual(IntegrationConstants.ServiceNames.Order()))
        {
            throw new InvalidOperationException("Configure exactly the nine supported services.");
        }

        foreach (var (id, service) in options.Services)
        {
            if (
                service.Audience != SecurityConstants.AudiencePrefix + id
                || !Uri.TryCreate(service.Address, UriKind.Absolute, out var address)
                || !string.IsNullOrEmpty(address.UserInfo)
                || address.AbsolutePath != "/"
                || !string.IsNullOrEmpty(address.Query)
                || !string.IsNullOrEmpty(address.Fragment)
                || address.Scheme != Uri.UriSchemeHttps
                    && !(address.Scheme == Uri.UriSchemeHttp && address.IsLoopback && environment.IsLocal())
            )
            {
                throw new InvalidOperationException($"Invalid destination or user audience for {id}.");
            }
        }
    }

    private static void ValidateLimits(GatewayOptions options)
    {
        if (
            options.ApiTimeoutSeconds is < 1 or > MaxTimeoutSeconds
            || options.FileTimeoutSeconds is < 1 or > MaxTimeoutSeconds
            || options.IpRequestsPerMinute is < 1 or > MaxRequestsPerMinute
            || options.AuthenticationRequestsPerMinute is < 1 or > MaxRequestsPerMinute
            || options.UserRequestsPerMinute is < 1 or > MaxRequestsPerMinute
        )
        {
            throw new InvalidOperationException("Configure bounded positive timeouts and rate limits.");
        }
    }

    private static void ValidateProxies(GatewayOptions options)
    {
        if (
            options.TrustedProxies.Concat(options.WorkloadAddresses).Any(address => !IPAddress.TryParse(address, out _))
            || options.ForwardedHosts.Length == 0
            || options.ForwardedHosts.Any(host =>
                string.IsNullOrWhiteSpace(host) || host.Contains('*') || host.Contains('/') || host.Contains(':')
            )
        )
        {
            throw new InvalidOperationException("Configure explicit proxy IP addresses and forwarded hosts.");
        }
    }

    private static void ValidateBrowserOrigins(GatewayOptions options, IHostEnvironment environment)
    {
        foreach (var origin in options.BrowserOrigins)
        {
            if (
                !Uri.TryCreate(origin, UriKind.Absolute, out var uri)
                || uri.GetLeftPart(UriPartial.Authority) != origin
                || !string.IsNullOrEmpty(uri.UserInfo)
                || uri.Scheme != Uri.UriSchemeHttps
                    && !(uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback && environment.IsDevelopment())
            )
            {
                throw new InvalidOperationException(
                    "Browser origins must be exact HTTPS origins (loopback HTTP in Development only)."
                );
            }
        }
    }

    /// <summary>Two routes may not share an identifier, nor a method and a path that differ only in parameter names.</summary>
    private static void ValidateRouteTable(IReadOnlyList<PublicRoute> routes)
    {
        if (
            routes.Count == 0
            || routes.Select(route => route.Id).Distinct(StringComparer.OrdinalIgnoreCase).Count() != routes.Count
            || routes
                .Select(route => route.Method + " " + PathParameter().Replace(route.Path, "{}"))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Count() != routes.Count
        )
        {
            throw new InvalidOperationException("Public routes must be nonempty and unambiguous.");
        }
    }

    /// <summary>
    /// A route belongs to a configured service, is a plain path under the public prefix (or one of the two discovery
    /// documents of Authentication), and is anonymous, an upload or a file transfer exactly when it is one of the
    /// operations fixed for that.
    /// </summary>
    private static void ValidateRoute(PublicRoute route, GatewayOptions options)
    {
        var operation = route.Method + " " + route.Path;
        var isDiscovery =
            route.Service == IntegrationConstants.Authentication
            && route.Method == HttpMethods.Get
            && route.Path is IntegrationConstants.OpenIdConfigurationPath or IntegrationConstants.JwksPath;
        var isUpload =
            route.Service == IntegrationConstants.DocumentManagement
            && route.Method == HttpMethods.Post
            && route.Path == IntegrationConstants.DocumentUploadPath;
        var isDownload =
            route.Service == IntegrationConstants.DocumentManagement
            && route.Method == HttpMethods.Get
            && route.Path == IntegrationConstants.DocumentDownloadPath;
        if (
            string.IsNullOrWhiteSpace(route.Id)
            || !options.Services.ContainsKey(route.Service)
            || !ApiConstants.RouteMethods.Contains(route.Method)
            || !route.Path.StartsWith(ApiConstants.PublicPathPrefix, StringComparison.Ordinal) && !isDiscovery
            || route.Path.IndexOfAny(['*', '?', '#', '\\']) >= 0
            || route.Path.Contains("//")
            || route.Path.Contains("..")
            || route.Anonymous
                != (
                    route.Service == IntegrationConstants.Authentication
                    && IntegrationConstants.AnonymousOperations.Contains(operation)
                )
            || route.Upload != isUpload
            || route.FileTransfer != (route.Upload || isDownload)
        )
        {
            throw new InvalidOperationException($"Invalid public route {route.Id}.");
        }
    }

    private static bool IsHttps(string value)
    {
        return Uri.TryCreate(value, UriKind.Absolute, out var uri)
            && uri.Scheme == Uri.UriSchemeHttps
            && string.IsNullOrEmpty(uri.UserInfo)
            && string.IsNullOrEmpty(uri.Query)
            && string.IsNullOrEmpty(uri.Fragment);
    }

    [GeneratedRegex("\\{[^}]+\\}")]
    private static partial Regex PathParameter();
}
