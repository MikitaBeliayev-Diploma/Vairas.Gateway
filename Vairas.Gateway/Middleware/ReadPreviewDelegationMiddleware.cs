namespace Vairas.Gateway.Middleware;

/// <summary>
/// Limits a request made on behalf of a user by the assistant to the operations the shared ReadPreviewV1 policy
/// allows for the owner service of the route. The body is left to the owner: the Gateway relays it as a stream.
/// </summary>
public sealed class ReadPreviewDelegationMiddleware(RequestDelegate next)
{
    public Task InvokeAsync(HttpContext http)
    {
        return ReadPreviewDelegation.EnforceAsync(http, next, http.FindProxyRoute()?.ClusterId ?? "", false);
    }
}
