namespace Vairas.Gateway.ServiceTests.Infrastructure;

/// <summary>
/// The real Document Management application on its own database. Blob storage, the virus scanner and PDF rendering
/// are replaced, and its calls to the other owners go to the applications of this test run.
/// </summary>
public sealed class DocumentsFactory(string backend, EnvironmentFixture owners, Dictionary<string, string?> config)
    : WebApplicationFactory<DocumentsProgram>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        var root = Path.Combine(backend, "Vairas.DocumentManagement", "Vairas.DocumentManagement");
        builder.UseEnvironment("Testing").UseContentRoot(root);
        // The service reads its connection strings before the host is built; only host settings are visible that early.
        foreach (
            var (key, value) in config.Where(p => p.Key.StartsWith("ConnectionStrings:", StringComparison.Ordinal))
        )
        {
            builder.UseSetting(key, value);
        }

        builder.ConfigureAppConfiguration(
            (_, configuration) =>
            {
                configuration.Sources.Clear();
                configuration.AddJsonFile(Path.Combine(root, "appsettings.json")).AddInMemoryCollection(config);
            }
        );
        builder.ConfigureLogging(logging => logging.ClearProviders());
        builder.ConfigureServices(services =>
        {
            services.AddSingleton(DocumentAdapters.Storage());
            services.AddSingleton(DocumentAdapters.Scanner());
            services.AddSingleton(DocumentAdapters.Renderer());
            services
                .AddHttpClient("dependencies")
                .ConfigurePrimaryHttpMessageHandler(() => new OwnerRoutingHandler(owners));
            foreach (var scheme in new[] { "User", "Workload" })
            {
                services.Configure<JwtBearerOptions>(scheme, options =>
                    options.ConfigurationManager = IssuerMetadata.Of(owners.Auth)
                );
            }
        });
    }
}
