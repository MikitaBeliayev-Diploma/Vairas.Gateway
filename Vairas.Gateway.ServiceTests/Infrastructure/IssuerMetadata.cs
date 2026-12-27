namespace Vairas.Gateway.ServiceTests.Infrastructure;

public static class IssuerMetadata
{
    /// <summary>The discovery document and keys of the Authentication application of this test run.</summary>
    public static ConfigurationManager<OpenIdConnectConfiguration> Of(HttpClient auth)
    {
        return new(
            "https://localhost:7100/.well-known/openid-configuration",
            new OpenIdConnectConfigurationRetriever(),
            new HttpDocumentRetriever(auth) { RequireHttps = true }
        );
    }
}
