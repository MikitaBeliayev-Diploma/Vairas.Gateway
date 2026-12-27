namespace Vairas.Gateway.Constants;

/// <summary>Claim names and the fixed parts of the user tokens the Gateway accepts.</summary>
public static class SecurityConstants
{
    public const string SubjectClaim = "sub";
    public const string SessionClaim = "sid";
    public const string BearerChallenge = "Bearer";

    /// <summary>The audience of a user token for a service is this prefix followed by the name of the service.</summary>
    public const string AudiencePrefix = "vairas-";

    public const int ClockSkewSeconds = 30;
    public const string InvalidUserBinding = "Invalid user binding.";
}
