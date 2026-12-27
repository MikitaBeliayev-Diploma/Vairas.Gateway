namespace Vairas.Gateway.Health;

/// <summary>Marks a health endpoint, so that probes are not counted against the limit of an address.</summary>
public sealed record HealthEndpoint;
