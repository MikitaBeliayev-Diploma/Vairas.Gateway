namespace Vairas.Gateway.Tests.Api;

[Category("Integration")]
public sealed class MetadataTests : GatewayTests
{
    [Test]
    public async Task HTTPS_discovery_provides_keys_for_the_configured_user_issuer()
    {
        await using var gateway = await World.StartGatewayAsync();
        var options = gateway
            .App.Services.GetRequiredService<IOptionsMonitor<JwtBearerOptions>>()
            .Get("user-management");
        var configuration = await options.ConfigurationManager!.GetConfigurationAsync(default);
        Assert.That(configuration.Issuer, Is.EqualTo(World.Issuer));
        Assert.That(configuration.SigningKeys, Is.Not.Empty);
        var validation = options.TokenValidationParameters.Clone();
        validation.IssuerSigningKeys = configuration.SigningKeys;
        var principal = new JwtSecurityTokenHandler { MapInboundClaims = false }.ValidateToken(
            World.Token(),
            validation,
            out _
        );
        Assert.That(principal.Identity?.IsAuthenticated, Is.True);
    }
}
