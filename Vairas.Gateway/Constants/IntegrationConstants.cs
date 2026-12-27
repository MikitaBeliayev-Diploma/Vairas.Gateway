namespace Vairas.Gateway.Constants;

/// <summary>The owner services behind the Gateway and the operations it treats differently from the rest.</summary>
public static class IntegrationConstants
{
    public const string Authentication = "authentication";
    public const string UserManagement = "user-management";
    public const string SchoolManagement = "school-management";
    public const string Scheduling = "scheduling";
    public const string VehicleManagement = "vehicle-management";
    public const string LearningTracking = "learning-tracking";
    public const string Notifications = "notifications";
    public const string DocumentManagement = "document-management";
    public const string Chat = "chat";

    /// <summary>Exactly these services are configured; a route to any other service is refused at startup.</summary>
    public static readonly string[] ServiceNames =
    [
        Authentication,
        UserManagement,
        SchoolManagement,
        Scheduling,
        VehicleManagement,
        LearningTracking,
        Notifications,
        DocumentManagement,
        Chat,
    ];

    public const string OpenIdConfigurationPath = "/.well-known/openid-configuration";
    public const string JwksPath = "/.well-known/jwks.json";

    /// <summary>The operations of Authentication a caller reaches without a token, as "METHOD path".</summary>
    public static readonly string[] AnonymousOperations =
    [
        "POST /api/v1/auth/registrations",
        "POST /api/v1/auth/login",
        "POST /api/v1/auth/refresh",
        "POST /api/v1/auth/challenges",
        "POST /api/v1/auth/challenges/completion",
        "POST /api/v1/auth/oidc/requests",
        "POST /api/v1/auth/oidc/callback",
        "GET " + OpenIdConfigurationPath,
        "GET " + JwksPath,
    ];

    public const string DocumentUploadPath = "/api/v1/schools/{schoolId}/document-files";
    public const string DocumentDownloadPath = "/api/v1/document-downloads/{grantId}";

    /// <summary>A file of 20 MiB and the multipart envelope around it.</summary>
    public const long UploadBodyLimit = 21 * 1024 * 1024;

    public const long ChatBodyLimit = 65536;

    /// <summary>A chat message waits for the answer of the model, which takes longer than an ordinary call.</summary>
    public const string ChatMessagesPathSuffix = "/messages";
    public const int ChatTimeoutSeconds = 75;

    /// <summary>Seconds an owner may stay silent while the proxy is streaming a request or a response.</summary>
    public const int ActivityTimeoutSeconds = 120;
}
