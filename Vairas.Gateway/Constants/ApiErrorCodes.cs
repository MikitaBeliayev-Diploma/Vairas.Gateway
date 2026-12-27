namespace Vairas.Gateway.Constants;

/// <summary>
/// Machine-readable codes in the <c>code</c> field of a problem response the Gateway writes itself. An answer of an
/// owner service passes through unchanged and carries the code of that service.
/// </summary>
public static class ApiErrorCodes
{
    public const string AccessDenied = "ACCESS_DENIED";
    public const string AuthenticationRequired = "AUTHENTICATION_REQUIRED";
    public const string GatewayFailure = "GATEWAY_FAILURE";
    public const string HttpError = "HTTP_ERROR";
    public const string InvalidRequest = "INVALID_REQUEST";
    public const string RateLimited = "RATE_LIMITED";
    public const string RequestTooLarge = "REQUEST_TOO_LARGE";
    public const string TlsRequired = "TLS_REQUIRED";
    public const string UpstreamFailure = "UPSTREAM_FAILURE";
    public const string UpstreamTimeout = "UPSTREAM_TIMEOUT";
    public const string UpstreamUnavailable = "UPSTREAM_UNAVAILABLE";
}
