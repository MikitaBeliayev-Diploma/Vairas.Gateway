namespace Vairas.Gateway.Configuration;

/// <summary>
/// Binds the gateway settings and public routes. Validation is eager (before any service is registered) because the
/// proxy routes, clusters and one authentication scheme per service are materialized from these values at
/// registration time.
/// </summary>
public static class OptionsConfiguration
{
    /// <summary>
    /// Adds the route table, the optional local override file, environment variables and the command line (in that
    /// order of precedence).
    /// </summary>
    public static ConfigurationManager AddGatewayConfigurationSources(
        this ConfigurationManager configuration,
        string[] args
    )
    {
        configuration.AddJsonFile(ConfigurationConstants.RoutesFile, optional: false, reloadOnChange: false);
        configuration.AddJsonFile(ConfigurationConstants.LocalSettingsFile, optional: true, reloadOnChange: false);
        // Keep environment and command-line configuration above the optional local file.
        configuration.AddEnvironmentVariables().AddCommandLine(args);
        return configuration;
    }

    public static (GatewayOptions Settings, PublicRoute[] Routes) BindAndValidate(
        IConfiguration configuration,
        IHostEnvironment environment
    )
    {
        var settings = configuration.GetSection(ConfigurationConstants.GatewaySection).Get<GatewayOptions>() ?? new();
        var routes = configuration.GetSection(ConfigurationConstants.PublicRoutesSection).Get<PublicRoute[]>() ?? [];
        GatewayOptionsValidator.Validate(settings, routes, environment);
        return (settings, routes);
    }

    public static IServiceCollection AddGatewayOptions(this IServiceCollection services, GatewayOptions settings)
    {
        services.AddSingleton(settings);
        return services;
    }

    /// <summary>
    /// A host on a developer's machine or in a test run. Only such a host may reach owners over loopback HTTP and
    /// serve the OpenAPI document.
    /// </summary>
    public static bool IsLocal(this IHostEnvironment environment)
    {
        return environment.IsDevelopment() || environment.IsEnvironment(ConfigurationConstants.TestingEnvironment);
    }
}
