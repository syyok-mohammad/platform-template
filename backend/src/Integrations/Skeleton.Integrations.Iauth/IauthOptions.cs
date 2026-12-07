namespace Skeleton.Integrations.Iauth;

/// <summary>
/// Configuration section <c>Identity:Iauth</c>. The iauth client itself reads <c>InternalAuthClient</c> (Mode, BaseUrl, ClientId; the secret
/// comes from the <c>IAUTH_CLIENT_SECRET</c> environment variable).
/// <code>
/// "Identity": { "Iauth": { "Enabled": true, "ClientId": "myapp", "Otp": "Server",
///                          "Features": { "Sso": true, "Directory": false, "Notifications": false } } }
/// </code>
/// </summary>
public sealed class IauthOptions
{
    public const string Section = "Identity:Iauth";

    /// <summary>False: iauth is not offered at sign-in and nothing calls it (local accounts only).</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>The client id this application is registered with in iauth (<c>InternalAuth:Clients:&lt;id&gt;</c> on the iauth side).</summary>
    public string ClientId { get; set; } = "skeleton";

    public string DisplayName { get; set; } = "Organization account";

    public string DisplayNameAr { get; set; } = "حساب الجهة";

    /// <summary>iauth base URL as the browser reaches it (SSO). Empty = <c>InternalAuthClient:BaseUrl</c>.</summary>
    public string BrowserBaseUrl { get; set; } = string.Empty;

    /// <summary>
    /// Second factor by e-mail OTP:
    /// <list type="bullet">
    /// <item><c>Server</c> (default): follow iauth's <c>RequireOtp</c> for this client.</item>
    /// <item><c>Required</c>: always ask for the OTP, even when iauth would not.</item>
    /// <item><c>Disabled</c>: never ask. iauth must also have <c>RequireOtp=false</c> for this client, or it refuses to complete the sign-in.</item>
    /// </list>
    /// In Mock mode the in-process iauth follows this setting.
    /// </summary>
    public IauthOtpMode Otp { get; set; } = IauthOtpMode.Server;

    public IauthFeatures Features { get; set; } = new();
}

public enum IauthOtpMode { Server, Required, Disabled }

public sealed class IauthFeatures
{
    /// <summary>Silent sign-in with the iauth browser session (other SSO apps). Needs <c>Mode=Remote</c>.</summary>
    public bool Sso { get; set; } = true;

    /// <summary>Search people in the directory (AD through iauth), e.g. to grant roles before a first sign-in.</summary>
    public bool Directory { get; set; }

    /// <summary>Send platform e-mails through iauth (<c>POST /notifications/email</c>); the iauth client must have <c>UseEmailNotifications</c>.</summary>
    public bool Notifications { get; set; }
}
