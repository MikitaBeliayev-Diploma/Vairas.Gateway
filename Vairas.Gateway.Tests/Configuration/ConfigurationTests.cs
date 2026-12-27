namespace Vairas.Gateway.Tests.Configuration;

[Category("Unit")]
public sealed class ConfigurationTests
{
    public static (GatewayOptions Options, PublicRoute[] Routes) Load()
    {
        var configuration = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json")
            .AddJsonFile("routes.json")
            .Build();
        return (
            configuration.GetSection("Gateway").Get<GatewayOptions>()!,
            configuration.GetSection("PublicRoutes").Get<PublicRoute[]>()!
        );
    }

    [Test]
    public void Defaults_cover_all_owners_and_only_the_explicit_anonymous_surface()
    {
        var (options, routes) = Load();
        GatewayOptionsValidator.Validate(options, routes, Environment(Environments.Development));
        Assert.That(routes.Select(r => r.Service).Distinct().Count(), Is.EqualTo(9));
        Assert.That(routes.Count(r => r.Anonymous), Is.EqualTo(9));
        Assert.That(routes.Count(r => r.FileTransfer), Is.EqualTo(2));
        Assert.That(routes.Count(r => r.Upload), Is.EqualTo(1));
        foreach (var route in routes)
        {
            var config = route.ToRouteConfig();
            Assert.That(config.AuthorizationPolicy, Is.EqualTo(route.Anonymous ? "Anonymous" : route.Service));
            Assert.That(
                config.TimeoutPolicy,
                Is.EqualTo(
                    route.FileTransfer ? "files"
                    : route.Service == "chat"
                    && route.Method == "POST"
                    && route.Path.EndsWith("/messages", StringComparison.Ordinal)
                        ? "chat"
                    : "api"
                )
            );
            Assert.That(
                config.MaxRequestBodySize,
                Is.EqualTo(
                    route.Upload ? 21 * 1024 * 1024
                    : route.Service == "chat" ? 65536
                    : (long?)null
                )
            );
        }
        foreach (var (id, service) in options.Services)
        {
            var cluster = service.ToClusterConfig(id);
            Assert.That(cluster.Destinations![id].Address, Is.EqualTo(service.Address));
            Assert.That(cluster.HttpClient!.DangerousAcceptAnyServerCertificate, Is.Null);
        }
    }

    [TestCase("issuer-http")]
    [TestCase("issuer-slash")]
    [TestCase("metadata-http")]
    [TestCase("service-missing")]
    [TestCase("service-extra")]
    [TestCase("audience")]
    [TestCase("address-http")]
    [TestCase("address-path")]
    [TestCase("address-user")]
    [TestCase("address-query")]
    [TestCase("address-fragment")]
    [TestCase("address-malformed")]
    [TestCase("timeout-zero")]
    [TestCase("timeout-huge")]
    [TestCase("file-timeout-zero")]
    [TestCase("ip-limit-zero")]
    [TestCase("auth-limit-zero")]
    [TestCase("user-limit-zero")]
    [TestCase("proxy-hostname")]
    [TestCase("forwarded-host-empty")]
    [TestCase("forwarded-host-wildcard")]
    [TestCase("origin-wildcard")]
    [TestCase("origin-path")]
    [TestCase("origin-user")]
    [TestCase("origin-nonlocal-http")]
    public void Unsafe_settings_fail_before_listening(string variant)
    {
        var (options, routes) = Load();
        switch (variant)
        {
            case "issuer-http":
                options.Issuer = "http://localhost:7100";
                break;
            case "issuer-slash":
                options.Issuer += "/";
                break;
            case "metadata-http":
                options.MetadataAddress = "http://localhost:7100/.well-known/openid-configuration";
                break;
            case "service-missing":
                options.Services.Remove("authentication");
                break;
            case "service-extra":
                options.Services["unknown-service"] = new();
                break;
            case "audience":
                options.Services["user-management"].Audience = "vairas-user-management-internal";
                break;
            case "address-http":
                options.Services["user-management"].Address = "http://service.invalid/";
                break;
            case "address-path":
                options.Services["user-management"].Address += "internal/";
                break;
            case "address-user":
                options.Services["user-management"].Address = "https://user:secret@localhost:7001/";
                break;
            case "address-query":
                options.Services["user-management"].Address += "?secret=anything";
                break;
            case "address-fragment":
                options.Services["user-management"].Address += "#fragment";
                break;
            case "address-malformed":
                options.Services["user-management"].Address = "invalid";
                break;
            case "timeout-zero":
                options.ApiTimeoutSeconds = 0;
                break;
            case "timeout-huge":
                options.ApiTimeoutSeconds = 601;
                break;
            case "file-timeout-zero":
                options.FileTimeoutSeconds = 0;
                break;
            case "ip-limit-zero":
                options.IpRequestsPerMinute = 0;
                break;
            case "auth-limit-zero":
                options.AuthenticationRequestsPerMinute = 0;
                break;
            case "user-limit-zero":
                options.UserRequestsPerMinute = 0;
                break;
            case "proxy-hostname":
                options.TrustedProxies = ["load-balancer"];
                break;
            case "forwarded-host-empty":
                options.ForwardedHosts = [];
                break;
            case "forwarded-host-wildcard":
                options.ForwardedHosts = ["*"];
                break;
            case "origin-wildcard":
                options.BrowserOrigins = ["*"];
                break;
            case "origin-path":
                options.BrowserOrigins = ["https://web.invalid/path"];
                break;
            case "origin-user":
                options.BrowserOrigins = ["https://user@web.invalid"];
                break;
            case "origin-nonlocal-http":
                options.BrowserOrigins = ["http://web.invalid"];
                break;
            default:
                throw new InvalidOperationException();
        }
        Assert.Throws<InvalidOperationException>(() =>
            GatewayOptionsValidator.Validate(options, routes, Environment(Environments.Development))
        );
    }

    [TestCase("internal")]
    [TestCase("workload-token")]
    [TestCase("catch-all")]
    [TestCase("method")]
    [TestCase("duplicate-id")]
    [TestCase("duplicate-pattern")]
    [TestCase("anonymous-business")]
    [TestCase("protected-login")]
    [TestCase("unknown-service")]
    [TestCase("upload-flag")]
    [TestCase("file-flag")]
    [TestCase("empty")]
    public void Unsafe_or_ambiguous_catalogues_fail_before_listening(string variant)
    {
        var (options, routes) = Load();
        var index = Array.FindIndex(routes, r => r.Path == "/api/v1/users/me");
        var route = routes[index];
        switch (variant)
        {
            case "internal":
                routes[index] = route with { Path = "/internal/v1/users" };
                break;
            case "workload-token":
                routes[index] = route with { Path = "/connect/token" };
                break;
            case "catch-all":
                routes[index] = route with { Path = "/api/v1/{**path}" };
                break;
            case "method":
                routes[index] = route with { Method = "TRACE" };
                break;
            case "duplicate-id":
                routes[index] = route with { Id = routes[0].Id };
                break;
            case "duplicate-pattern":
                routes = [route, route with { Id = "second-owner", Service = "school-management" }];
                break;
            case "anonymous-business":
                routes[index] = route with { Anonymous = true };
                break;
            case "protected-login":
                index = Array.FindIndex(routes, r => r.Path == "/api/v1/auth/login");
                routes[index] = routes[index] with { Anonymous = false };
                break;
            case "unknown-service":
                routes[index] = route with { Service = "unknown-service" };
                break;
            case "upload-flag":
                routes[index] = route with { Upload = true };
                break;
            case "file-flag":
                routes[index] = route with { FileTransfer = true };
                break;
            case "empty":
                routes = [];
                break;
        }
        Assert.Throws<InvalidOperationException>(() =>
            GatewayOptionsValidator.Validate(options, routes, Environment(Environments.Development))
        );
    }

    [Test]
    public void Production_requires_HTTPS_downstream_and_origins_while_test_HTTP_is_loopback_only()
    {
        var (options, routes) = Load();
        var production = Environment(Environments.Production);
        options.BrowserOrigins = ["http://localhost:4200"];
        Assert.Throws<InvalidOperationException>(() => GatewayOptionsValidator.Validate(options, routes, production));
        options.BrowserOrigins = ["https://web.example.test"];
        options.TrustedProxies = ["10.0.0.10"];
        GatewayOptionsValidator.Validate(options, routes, production);
        options.Services["user-management"].Address = "http://127.0.0.1:7001/";
        Assert.Throws<InvalidOperationException>(() => GatewayOptionsValidator.Validate(options, routes, production));
        GatewayOptionsValidator.Validate(options, routes, Environment("Testing"));
    }

    private static IHostEnvironment Environment(string name)
    {
        return Mock.Of<IHostEnvironment>(environment => environment.EnvironmentName == name);
    }
}
