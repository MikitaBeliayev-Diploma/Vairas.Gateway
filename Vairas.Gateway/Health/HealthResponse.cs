namespace Vairas.Gateway.Health;

/// <summary>Health of the Gateway process and its validated startup configuration.</summary>
public sealed record HealthResponse(string Status)
{
    public const string Healthy = "Healthy";
}
