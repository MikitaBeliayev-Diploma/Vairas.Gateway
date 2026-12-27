namespace Vairas.Gateway.Configuration;

public static class AuthenticationConfiguration
{
    /// <summary>
    /// One bearer scheme and one authorization policy per owner service, each bound to the user audience of that
    /// service: a token issued for one service is not accepted on a route of another.
    /// </summary>
    public static IServiceCollection AddGatewayAuthentication(this IServiceCollection services, GatewayOptions settings)
    {
        var authentication = services.AddAuthentication();
        services.AddAuthorizationBuilder();
        foreach (var (service, destination) in settings.Services)
        {
            authentication.AddJwtBearer(service, options => ConfigureBearer(options, settings, destination));
            services
                .AddAuthorizationBuilder()
                .AddPolicy(service, policy => policy.AddAuthenticationSchemes(service).RequireAuthenticatedUser());
        }
        return services;
    }

    private static void ConfigureBearer(
        JwtBearerOptions options,
        GatewayOptions settings,
        ServiceDestination destination
    )
    {
        options.MetadataAddress = settings.MetadataAddress;
        options.RequireHttpsMetadata = true;
        options.MapInboundClaims = false;
        options.IncludeErrorDetails = false;
        options.RefreshOnIssuerKeyNotFound = true;
        options.TokenValidationParameters = new()
        {
            ValidIssuer = settings.Issuer,
            ValidateIssuer = true,
            ValidAudience = destination.Audience,
            ValidateAudience = true,
            ValidateLifetime = true,
            RequireExpirationTime = true,
            RequireSignedTokens = true,
            ValidateIssuerSigningKey = true,
            ValidAlgorithms = [SecurityAlgorithms.RsaSha256],
            ClockSkew = TimeSpan.FromSeconds(SecurityConstants.ClockSkewSeconds),
            NameClaimType = SecurityConstants.SubjectClaim,
        };
        options.Events = new()
        {
            OnTokenValidated = context =>
            {
                if (
                    !HasOneIdentifier(context.Principal, SecurityConstants.SubjectClaim)
                    || !HasOneIdentifier(context.Principal, SecurityConstants.SessionClaim)
                )
                {
                    context.Fail(SecurityConstants.InvalidUserBinding);
                }

                return Task.CompletedTask;
            },
            OnChallenge = context =>
            {
                context.HandleResponse();
                context.Response.Headers.WWWAuthenticate = SecurityConstants.BearerChallenge;
                return context.HttpContext.WriteProblemAsync(
                    StatusCodes.Status401Unauthorized,
                    ApiErrorCodes.AuthenticationRequired,
                    ApiConstants.AuthenticationRequiredTitle
                );
            },
            OnForbidden = context =>
                context.HttpContext.WriteProblemAsync(
                    StatusCodes.Status403Forbidden,
                    ApiErrorCodes.AccessDenied,
                    ApiConstants.AccessDeniedTitle
                ),
        };
    }

    /// <summary>A user token names exactly one user and one session, each by a non-empty identifier.</summary>
    private static bool HasOneIdentifier(ClaimsPrincipal? principal, string name)
    {
        return principal?.FindAll(name).ToArray() is { Length: 1 } claims
            && Guid.TryParse(claims[0].Value, out var id)
            && id != Guid.Empty;
    }
}
