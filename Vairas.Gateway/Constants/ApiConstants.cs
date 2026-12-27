namespace Vairas.Gateway.Constants;

/// <summary>Header names, request items, paths and the fields and titles of the problem responses of the Gateway.</summary>
public static class ApiConstants
{
    public const string CorrelationHeader = "X-Correlation-ID";
    public const string IdempotencyKeyHeader = "Idempotency-Key";
    public const string AuthorizationHeader = "Authorization";
    public const string ContentTypeHeader = "Content-Type";
    public const string ContentDispositionHeader = "Content-Disposition";
    public const string LocationHeader = "Location";
    public const string RetryAfterHeader = "Retry-After";
    public const string ChallengeHeader = "WWW-Authenticate";

    /// <summary>The request item and the log scope property that carry the correlation identifier.</summary>
    public const string CorrelationIdItem = "CorrelationId";

    /// <summary>The request item set when the deadline of the route passed while the owner was answering.</summary>
    public const string DeadlineItem = "GatewayDeadline";

    public const string HealthPathPrefix = "/health";
    public const string ApiPathPrefix = "/api/";
    public const string PublicPathPrefix = "/api/v1/";

    public const string ProblemContentType = "application/problem+json";
    public const string ProblemType = "about:blank";
    public const string ProblemCodeField = "code";
    public const string ProblemCorrelationIdField = "correlationId";
    public const string ProblemTraceIdField = "traceId";

    public const string TlsRequiredTitle = "HTTPS is required.";
    public const string UpstreamFailedTitle = "The service could not complete the request.";
    public const string UpstreamTimeoutTitle = "The service did not respond in time.";
    public const string RequestFailedTitle = "The request could not be processed.";
    public const string RequestTooLargeTitle = "The request body is too large.";
    public const string RateLimitedTitle = "Try again later.";
    public const string AuthenticationRequiredTitle = "Authentication required.";
    public const string AccessDeniedTitle = "Access denied.";

    /// <summary>Seconds a client is told to wait when the limiter does not say when the window ends.</summary>
    public const int DefaultRetryAfterSeconds = 60;

    public const string UnknownClient = "unknown";

    /// <summary>The methods a public route may have and a browser may send.</summary>
    public static readonly string[] RouteMethods = ["GET", "POST", "PUT", "PATCH", "DELETE"];

    public const string PreflightMethod = "OPTIONS";

    /// <summary>
    /// Headers a client may not set: they would claim an identity, a school or a permission, describe an earlier
    /// proxy, or replace the method of the request.
    /// </summary>
    public static readonly string[] ReservedHeaderPrefixes =
    [
        "X-User-",
        "X-Actor-",
        "X-Identity-",
        "X-School-",
        "X-Membership-",
        "X-Permission-",
    ];

    public static readonly string[] ReservedHeaders =
    [
        "Forwarded",
        "X-Http-Method-Override",
        "X-Http-Method",
        "X-Method-Override",
    ];

    /// <summary>The CORS headers of an owner; the browser sees only the policy of the Gateway.</summary>
    public static readonly string[] OwnerCorsHeaders =
    [
        "Access-Control-Allow-Origin",
        "Access-Control-Allow-Credentials",
        "Access-Control-Allow-Headers",
        "Access-Control-Allow-Methods",
        "Access-Control-Expose-Headers",
        "Access-Control-Max-Age",
    ];
}
