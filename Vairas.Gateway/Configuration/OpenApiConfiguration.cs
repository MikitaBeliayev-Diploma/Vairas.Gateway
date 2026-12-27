namespace Vairas.Gateway.Configuration;

public static class OpenApiConfiguration
{
    public static IServiceCollection AddOpenApiDocument(this IServiceCollection services)
    {
        return services.AddOpenApi();
    }

    /// <summary>The OpenAPI document is served only by local Development and Testing hosts.</summary>
    public static WebApplication MapOpenApiDocument(this WebApplication app)
    {
        if (app.Environment.IsLocal())
        {
            app.MapOpenApi();
        }

        return app;
    }
}
