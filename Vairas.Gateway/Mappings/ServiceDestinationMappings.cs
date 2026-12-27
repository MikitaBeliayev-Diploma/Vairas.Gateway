namespace Vairas.Gateway.Mappings;

public static class ServiceDestinationMappings
{
    /// <summary>The cluster of one owner service: a single destination, relayed without buffering.</summary>
    public static ClusterConfig ToClusterConfig(this ServiceDestination service, string id)
    {
        return new()
        {
            ClusterId = id,
            Destinations = new Dictionary<string, DestinationConfig> { [id] = new() { Address = service.Address } },
            HttpClient = new HttpClientConfig { EnableMultipleHttp2Connections = true },
            HttpRequest = new ForwarderRequestConfig
            {
                ActivityTimeout = TimeSpan.FromSeconds(IntegrationConstants.ActivityTimeoutSeconds),
                AllowResponseBuffering = false,
            },
        };
    }
}
