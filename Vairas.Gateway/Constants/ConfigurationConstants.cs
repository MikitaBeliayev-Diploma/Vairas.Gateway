namespace Vairas.Gateway.Constants;

/// <summary>Names of the configuration files, sections and keys the Gateway reads.</summary>
public static class ConfigurationConstants
{
    public const string RoutesFile = "routes.json";
    public const string LocalSettingsFile = "appsettings.Local.json";
    public const string GatewaySection = "Gateway";
    public const string PublicRoutesSection = "PublicRoutes";
    public const string OtlpEndpointKey = "OTEL_EXPORTER_OTLP_ENDPOINT";

    /// <summary>
    /// The environment of the test hosts. Like Development it may reach owners over loopback HTTP and serves the
    /// OpenAPI document; every other environment may not.
    /// </summary>
    public const string TestingEnvironment = "Testing";
}
