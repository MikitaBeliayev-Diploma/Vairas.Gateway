namespace Vairas.Gateway.Utils;

public static class HttpContextExtensions
{
    /// <summary>
    /// Writes the problem response every refusal of the Gateway itself has. When the response has already started
    /// nothing truthful can be added to it, so the connection is aborted instead.
    /// </summary>
    public static Task WriteProblemAsync(this HttpContext http, int status, string code, string title)
    {
        if (http.Response.HasStarted)
        {
            http.Abort();
            return Task.CompletedTask;
        }
        http.Response.StatusCode = status;
        http.Response.ContentLength = null;
        return http.Response.WriteAsJsonAsync(
            new ProblemDetails
            {
                Status = status,
                Title = title,
                Type = ApiConstants.ProblemType,
                Instance = http.Request.Path,
                Extensions =
                {
                    [ApiConstants.ProblemCodeField] = code,
                    [ApiConstants.ProblemCorrelationIdField] = http.Items[ApiConstants.CorrelationIdItem],
                    [ApiConstants.ProblemTraceIdField] = Activity.Current?.TraceId.ToString() ?? http.TraceIdentifier,
                },
            },
            options: null,
            contentType: ApiConstants.ProblemContentType,
            cancellationToken: http.RequestAborted
        );
    }

    /// <summary>The public route the request matched; null for a health probe or an unknown path.</summary>
    public static RouteConfig? FindProxyRoute(this HttpContext http)
    {
        return http.GetEndpoint()?.Metadata.GetMetadata<RouteModel>()?.Config;
    }

    /// <summary>The address of the caller as the key of a rate limit.</summary>
    public static string ClientAddress(this HttpContext http)
    {
        return http.Connection.RemoteIpAddress?.ToString() ?? ApiConstants.UnknownClient;
    }
}
