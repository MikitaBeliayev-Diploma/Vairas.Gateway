namespace Vairas.Gateway.Configuration;

public static class KestrelConfiguration
{
    /// <summary>The server does not name itself in its responses.</summary>
    public static IWebHostBuilder AddHardenedKestrel(this IWebHostBuilder webHost)
    {
        return webHost.ConfigureKestrel(kestrel => kestrel.AddServerHeader = false);
    }
}
