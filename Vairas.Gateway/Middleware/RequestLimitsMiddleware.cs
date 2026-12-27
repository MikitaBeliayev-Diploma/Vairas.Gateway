namespace Vairas.Gateway.Middleware;

/// <summary>
/// Refuses a request whose declared body is larger than its route allows, and remembers that the deadline of the
/// route passed, so that the failure of the proxy that follows is reported as a timeout.
/// </summary>
public sealed class RequestLimitsMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext http)
    {
        var timeout = http.Features.Get<IHttpRequestTimeoutFeature>();
        var maxSize = http.FindProxyRoute()?.MaxRequestBodySize;
        if (maxSize.HasValue && http.Request.ContentLength > maxSize)
        {
            await http.WriteProblemAsync(
                StatusCodes.Status413PayloadTooLarge,
                ApiErrorCodes.RequestTooLarge,
                ApiConstants.RequestTooLargeTitle
            );
            return;
        }
        try
        {
            await next(http);
        }
        finally
        {
            if (timeout?.RequestTimeoutToken.IsCancellationRequested == true)
            {
                http.Items[ApiConstants.DeadlineItem] = true;
            }
        }
    }
}
