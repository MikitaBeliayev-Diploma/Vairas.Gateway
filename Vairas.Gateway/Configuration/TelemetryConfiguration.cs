namespace Vairas.Gateway.Configuration;

public static class TelemetryConfiguration
{
    /// <summary>Traces and metrics of the incoming and the relayed requests; exported when a collector is configured.</summary>
    public static IServiceCollection AddServiceTelemetry(this IServiceCollection services, IConfiguration configuration)
    {
        var exportToCollector = !string.IsNullOrEmpty(configuration[ConfigurationConstants.OtlpEndpointKey]);
        services
            .AddOpenTelemetry()
            .ConfigureResource(resource => resource.AddService(TelemetryConstants.ServiceName))
            .WithTracing(tracing =>
            {
                tracing.AddAspNetCoreInstrumentation().AddHttpClientInstrumentation();
                if (exportToCollector)
                {
                    tracing.AddOtlpExporter();
                }
            })
            .WithMetrics(metrics =>
            {
                metrics.AddAspNetCoreInstrumentation().AddHttpClientInstrumentation();
                if (exportToCollector)
                {
                    metrics.AddOtlpExporter();
                }
            });
        return services;
    }
}
