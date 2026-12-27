namespace Vairas.Gateway.Middleware;

/// <summary>
/// The outermost step of every request: gives it a correlation identifier, removes the headers a client may not set,
/// refuses cleartext from another machine, turns a failure of the proxy or of the Gateway into a problem response,
/// and writes one log line with the outcome.
/// </summary>
public sealed partial class RequestBoundaryMiddleware(RequestDelegate next, ILogger<RequestBoundaryMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext http)
    {
        var correlation = Correlate(http);
        RemoveReservedHeaders(http);
        var watch = Stopwatch.StartNew();
        using var scope = logger.BeginScope(
            new Dictionary<string, object> { [ApiConstants.CorrelationIdItem] = correlation }
        );
        try
        {
            if (IsRemoteCleartext(http))
            {
                await http.WriteProblemAsync(
                    StatusCodes.Status403Forbidden,
                    ApiErrorCodes.TlsRequired,
                    ApiConstants.TlsRequiredTitle
                );
                return;
            }
            await next(http);
            await DescribeFailureAsync(http);
        }
        catch (OperationCanceledException) when (http.RequestAborted.IsCancellationRequested)
        {
            http.Abort();
        }
        catch (Exception exception)
        {
            // Only the type is logged: the message of a failure in the Gateway can repeat a credential, a query or
            // a part of the body it was relaying.
            logger.LogError("Gateway request failed with {ExceptionType}", exception.GetType().Name);
            if (!http.RequestAborted.IsCancellationRequested)
            {
                await http.WriteProblemAsync(
                    StatusCodes.Status500InternalServerError,
                    ApiErrorCodes.GatewayFailure,
                    ApiConstants.RequestFailedTitle
                );
            }
        }
        finally
        {
            var route = http.FindProxyRoute();
            logger.LogInformation(
                "{Method} {RouteId} {Service} returned {StatusCode} in {ElapsedMs} ms",
                http.Request.Method,
                route?.RouteId ?? "unmatched",
                route?.ClusterId ?? "gateway",
                http.Response.StatusCode,
                watch.ElapsedMilliseconds
            );
        }
    }

    /// <summary>
    /// Keeps the identifier the client sent when it is a single well-formed value and otherwise issues a new one;
    /// the owner and the client both receive it.
    /// </summary>
    private static string Correlate(HttpContext http)
    {
        var supplied = http.Request.Headers[ApiConstants.CorrelationHeader];
        var correlation =
            supplied.Count == 1 && CorrelationPattern().IsMatch(supplied[0]!)
                ? supplied[0]!
                : Guid.NewGuid().ToString("D");
        http.Items[ApiConstants.CorrelationIdItem] = correlation;
        http.Request.Headers[ApiConstants.CorrelationHeader] = correlation;
        http.Response.OnStarting(() =>
        {
            http.Response.Headers[ApiConstants.CorrelationHeader] = correlation;
            return Task.CompletedTask;
        });
        return correlation;
    }

    private static void RemoveReservedHeaders(HttpContext http)
    {
        foreach (var name in http.Request.Headers.Keys.Where(IsReservedHeader).ToArray())
        {
            http.Request.Headers.Remove(name);
        }
    }

    private static bool IsReservedHeader(string name)
    {
        return ApiConstants.ReservedHeaderPrefixes.Any(prefix =>
                name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
            ) || ApiConstants.ReservedHeaders.Any(header => name.Equals(header, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Local HTTP is useful for test fixtures; real ingress must establish HTTPS.</summary>
    private static bool IsRemoteCleartext(HttpContext http)
    {
        return !http.Request.IsHttps
            && !http.Request.Path.StartsWithSegments(ApiConstants.HealthPathPrefix)
            && (http.Connection.RemoteIpAddress is null || !IPAddress.IsLoopback(http.Connection.RemoteIpAddress));
    }

    /// <summary>
    /// After the pipeline: a failure of the proxy becomes a problem response, and so does an error status the Gateway
    /// itself produced without a body. An answer of an owner is never rewritten.
    /// </summary>
    private static async Task DescribeFailureAsync(HttpContext http)
    {
        var error = http.Features.Get<IForwarderErrorFeature>();
        if (error is not null)
        {
            if (http.RequestAborted.IsCancellationRequested)
            {
                return;
            }

            var (status, code) = error.Classify(http.Items.ContainsKey(ApiConstants.DeadlineItem));
            await http.WriteProblemAsync(status, code, ApiConstants.UpstreamFailedTitle);
        }
        else if (
            http.FindProxyRoute() is null
            && http.Response.StatusCode >= StatusCodes.Status400BadRequest
            && !http.Response.HasStarted
            && http.Response.ContentLength is null or 0
            && string.IsNullOrEmpty(http.Response.ContentType)
        )
        {
            await http.WriteProblemAsync(
                http.Response.StatusCode,
                ApiErrorCodes.HttpError,
                ApiConstants.RequestFailedTitle
            );
        }
    }

    [GeneratedRegex("^[A-Za-z0-9._-]{1,64}$")]
    private static partial Regex CorrelationPattern();
}
