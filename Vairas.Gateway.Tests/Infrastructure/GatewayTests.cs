namespace Vairas.Gateway.Tests.Infrastructure;

/// <summary>
/// Base of the tests that call a running Gateway over HTTP. Each test class has a world of its own: an issuer of
/// tokens and one listening double per owner service, started once for the class.
/// </summary>
public abstract class GatewayTests
{
    protected GatewayWorld World { get; private set; } = null!;

    [OneTimeSetUp]
    public async Task StartWorldAsync()
    {
        World = new GatewayWorld();
        await World.InitializeAsync();
    }

    [OneTimeTearDown]
    public async Task StopWorldAsync()
    {
        await World.DisposeAsync();
    }
}
