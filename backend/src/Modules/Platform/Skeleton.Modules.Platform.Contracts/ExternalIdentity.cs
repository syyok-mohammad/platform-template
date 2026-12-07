namespace Skeleton.Modules.Platform.Contracts;

/// <summary>
/// An identity provider outside the platform (ADR 0005): iauth today, OIDC / LDAP later. It proves who the user is; the platform keeps
/// the user row, roles and permissions and issues its own tokens. Same contract as DMP and SDLC, so adapters can be shared.
/// </summary>
public interface IExternalIdentityProvider
{
    /// <summary>Stable key used in configuration and the sign-in API, e.g. <c>iauth</c>.</summary>
    string Name { get; }

    string DisplayName { get; }

    string DisplayNameAr { get; }

    /// <summary>The browser can sign in silently with an SSO code obtained from the provider.</summary>
    bool SupportsSso { get; }

    /// <summary>Where the browser talks to the provider for SSO. Served at runtime by <c>GET /api/v1/auth/providers</c>.</summary>
    ExternalSsoEndpoint? BrowserSso { get; }

    Task<ExternalSignInResult> PasswordAsync(string userName, string password, CancellationToken cancellationToken);

    Task<ExternalSignInResult> SendCodeAsync(ExternalPendingSignIn pending, bool resend, CancellationToken cancellationToken);

    Task<ExternalSignInResult> VerifyCodeAsync(ExternalPendingSignIn pending, string code, CancellationToken cancellationToken);

    Task<ExternalSignInResult> RedeemSsoAsync(string code, CancellationToken cancellationToken);
}

public sealed record ExternalSsoEndpoint(string BaseUrl, string ClientId);

public enum ExternalSignInStatus { Succeeded, CodeRequired, Invalid, Unavailable }

/// <summary>The user as the provider knows them. <see cref="Subject"/> is the provider's stable key (case-insensitive).</summary>
public sealed record ExternalIdentity(
    string Subject,
    string UserName,
    string? Email,
    string DisplayName,
    string? DisplayNameAr,
    string? Department,
    string? EmployeeId,
    bool IsActive = true);

/// <summary>State of a sign-in waiting for a code; carried in the platform's signed step token, never stored server-side.</summary>
public sealed record ExternalPendingSignIn(string Provider, string PendingId, ExternalIdentity Identity, IReadOnlyList<string> AuthMethods);

public sealed record ExternalSignInResult
{
    public required ExternalSignInStatus Status { get; init; }
    public ExternalIdentity? Identity { get; init; }
    public ExternalPendingSignIn? Pending { get; init; }

    /// <summary><c>pwd</c>, <c>otp</c>, <c>sso</c>. Development bypasses must never report <c>otp</c>.</summary>
    public IReadOnlyList<string> AuthMethods { get; init; } = [];

    /// <summary>iauth: one-time code the browser hands to iauth after sign-in so other apps can SSO.</summary>
    public string? BrowserBindCode { get; init; }

    /// <summary>Where the code was sent, masked (e.g. <c>d***@example.org</c>).</summary>
    public string? CodeDestination { get; init; }

    /// <summary>For logs only: it may reveal whether an account exists.</summary>
    public string? Message { get; init; }

    public static ExternalSignInResult Invalid(string? message = null) => new() { Status = ExternalSignInStatus.Invalid, Message = message };
    public static ExternalSignInResult Unavailable(string? message = null) => new() { Status = ExternalSignInStatus.Unavailable, Message = message };
}

public static class AuthMethods
{
    public const string Password = "pwd";
    public const string Otp = "otp";
    public const string Sso = "sso";
    public const string OtpBypass = "otp_bypass";
}
