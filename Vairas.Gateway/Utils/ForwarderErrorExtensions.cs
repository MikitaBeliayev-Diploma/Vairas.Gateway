namespace Vairas.Gateway.Utils;

public static class ForwarderErrorExtensions
{
    /// <summary>
    /// The status and the code the Gateway answers when the proxy could not relay a request. A request the client
    /// itself made invalid keeps its own status; everything else is a failure of the owner.
    /// </summary>
    public static (int Status, string Code) Classify(this IForwarderErrorFeature error, bool deadline)
    {
        if (deadline || error.Error == ForwarderError.RequestTimedOut)
        {
            return (StatusCodes.Status504GatewayTimeout, ApiErrorCodes.UpstreamTimeout);
        }

        if (error.Error == ForwarderError.NoAvailableDestinations)
        {
            return (StatusCodes.Status503ServiceUnavailable, ApiErrorCodes.UpstreamUnavailable);
        }

        for (var exception = error.Exception; exception is not null; exception = exception.InnerException)
        {
            if (exception is BadHttpRequestException badRequest)
            {
                return (
                    badRequest.StatusCode,
                    badRequest.StatusCode == StatusCodes.Status413PayloadTooLarge
                        ? ApiErrorCodes.RequestTooLarge
                        : ApiErrorCodes.InvalidRequest
                );
            }
        }

        return (StatusCodes.Status502BadGateway, ApiErrorCodes.UpstreamFailure);
    }
}
