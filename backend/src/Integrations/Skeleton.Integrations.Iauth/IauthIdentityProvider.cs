using Microsoft.Extensions.Options;
using SASO.InternalAuth.Client;
using SASO.InternalAuth.Contracts;
using Skeleton.Modules.Platform.Contracts;
using ContractAuthMethods = Skeleton.Modules.Platform.Contracts.AuthMethods;

namespace Skeleton.Integrations.Iauth;

/// <summary>
/// iauth as an identity provider: AD password through iauth, OTP by e-mail through iauth, SSO codes from the iauth browser session.
/// iauth proves who the user is; the platform keeps the user row, roles and its own tokens. Ported from SDLC (Sdlc.Identity.Iauth).
/// </summary>
internal sealed class IauthIdentityProvider(IInternalAuthClient client, IOptions<InternalAuthClientOptions> clientOptions, IauthOptions options)
    : IExternalIdentityProvider
{
    public const string ProviderName = "iauth";

    public string Name => ProviderName;
    public string DisplayName => options.DisplayName;
    public string DisplayNameAr => options.DisplayNameAr;

    /// <summary>The in-process mock has no browser session, so SSO only works against the real service.</summary>
    public bool SupportsSso => options.Features.Sso && clientOptions.Value.Mode == InternalAuthClientMode.Remote;

    public ExternalSsoEndpoint? BrowserSso => SupportsSso ? BrowserEndpoint(clientOptions.Value, options) : null;

    internal static ExternalSsoEndpoint BrowserEndpoint(InternalAuthClientOptions client, IauthOptions adapter) =>
        new((string.IsNullOrWhiteSpace(adapter.BrowserBaseUrl) ? client.BaseUrl : adapter.BrowserBaseUrl).TrimEnd('/'), adapter.ClientId);

    public async Task<ExternalSignInResult> PasswordAsync(string userName, string password, CancellationToken cancellationToken)
    {
        var login = await client.LoginAsync(new LoginRequest { UserName = userName, Password = password }, cancellationToken).ConfigureAwait(false);
        switch (login.Status)
        {
            case LoginStatus.Succeeded when login.User is not null && login.LoginId is not null:
                var identity = Map(login.User);
                var askOtp = options.Otp switch
                {
                    IauthOtpMode.Required => true,
                    IauthOtpMode.Disabled => false,
                    _ => login.OtpRequired
                };
                if (askOtp)
                {
                    return new ExternalSignInResult
                    {
                        Status = ExternalSignInStatus.CodeRequired,
                        Identity = identity,
                        Pending = new ExternalPendingSignIn(ProviderName, login.LoginId, identity, [ContractAuthMethods.Password])
                    };
                }

                return ToResult(await client.CompleteAsync(new CompleteLoginRequest { LoginId = login.LoginId }, cancellationToken).ConfigureAwait(false));
            case LoginStatus.UpstreamUnavailable:
                return ExternalSignInResult.Unavailable(login.Message);
            default:
                return ExternalSignInResult.Invalid(login.Message);
        }
    }

    public async Task<ExternalSignInResult> SendCodeAsync(ExternalPendingSignIn pending, bool resend, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pending);
        var email = pending.Identity.Email;
        if (string.IsNullOrWhiteSpace(email)) return ExternalSignInResult.Invalid("The account has no e-mail address for the one-time code.");

        var sent = resend
            ? await client.ResendOtpAsync(new ResendOtpRequest { Email = email }, cancellationToken).ConfigureAwait(false)
            : await client.SendOtpAsync(new SendOtpRequest { LoginId = pending.PendingId, Email = email, DisplayName = pending.Identity.DisplayName }, cancellationToken)
                .ConfigureAwait(false);
        return sent.Success
            ? new ExternalSignInResult { Status = ExternalSignInStatus.CodeRequired, Identity = pending.Identity, Pending = pending, CodeDestination = Mask(email) }
            : ExternalSignInResult.Unavailable(sent.Message);
    }

    public async Task<ExternalSignInResult> VerifyCodeAsync(ExternalPendingSignIn pending, string code, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pending);
        var completed = await client.VerifyOtpAsync(new VerifyOtpRequest { Email = pending.Identity.Email ?? string.Empty, Code = code }, cancellationToken)
            .ConfigureAwait(false);
        return ToResult(completed);
    }

    public async Task<ExternalSignInResult> RedeemSsoAsync(string code, CancellationToken cancellationToken)
    {
        if (!SupportsSso) return ExternalSignInResult.Invalid("SSO is disabled.");
        var redeemed = await client.RedeemSsoAsync(new RedeemSsoRequest { Code = code }, cancellationToken).ConfigureAwait(false);
        if (redeemed.User is null) return ExternalSignInResult.Invalid(redeemed.Message);

        var identity = Map(redeemed.User);
        var amr = MapAmr(redeemed.Amr);
        // App-side "Required": an SSO session that never passed OTP must step up here too.
        if (redeemed.Status == SsoRedeemStatus.Succeeded && options.Otp == IauthOtpMode.Required && !amr.Contains(ContractAuthMethods.Otp))
            return ExternalSignInResult.Invalid("This application requires OTP; sign in with password and code.");
        return redeemed.Status switch
        {
            SsoRedeemStatus.Succeeded => new ExternalSignInResult { Status = ExternalSignInStatus.Succeeded, Identity = identity, AuthMethods = amr },
            SsoRedeemStatus.StepUpRequired when redeemed.LoginId is not null => new ExternalSignInResult
            {
                Status = ExternalSignInStatus.CodeRequired,
                Identity = identity,
                Pending = new ExternalPendingSignIn(ProviderName, redeemed.LoginId, identity, amr)
            },
            _ => ExternalSignInResult.Invalid(redeemed.Message)
        };
    }

    private static ExternalSignInResult ToResult(CompletedLogin completed) =>
        completed is { Success: true, User: not null }
            ? new ExternalSignInResult
            {
                Status = ExternalSignInStatus.Succeeded,
                Identity = Map(completed.User),
                AuthMethods = MapAmr(completed.Amr),
                BrowserBindCode = completed.SessionBindCode
            }
            : ExternalSignInResult.Invalid(completed.Message);

    /// <summary>iauth amr → platform amr. <c>otp_bypass</c> (development) stays distinct and never counts as <c>otp</c>.</summary>
    private static IReadOnlyList<string> MapAmr(IReadOnlyList<string>? amr) =>
        [.. (amr ?? []).Where(a => a is ContractAuthMethods.Password or ContractAuthMethods.Otp or ContractAuthMethods.Sso or ContractAuthMethods.OtpBypass).Distinct()];

    internal static ExternalIdentity Map(AdUser user)
    {
        var arabic = string.Join(' ', new[] { user.ArFirstName, user.ArSecondName, user.ArFamilyName }.Where(p => !string.IsNullOrWhiteSpace(p)));
        return new ExternalIdentity(
            Subject: user.UserName.ToLowerInvariant(),
            UserName: user.UserName.ToLowerInvariant(),
            Email: string.IsNullOrWhiteSpace(user.UserEmail) ? null : user.UserEmail,
            DisplayName: string.IsNullOrWhiteSpace(user.DisplayName) ? user.UserName : user.DisplayName,
            DisplayNameAr: string.IsNullOrWhiteSpace(arabic) ? null : arabic,
            Department: string.IsNullOrWhiteSpace(user.Department) ? null : user.Department,
            EmployeeId: string.IsNullOrWhiteSpace(user.EmployeeNumber) ? null : user.EmployeeNumber,
            IsActive: user.IsActive);
    }

    /// <summary><c>dev.user@example.org</c> → <c>d***@example.org</c>.</summary>
    internal static string Mask(string email)
    {
        var at = email.IndexOf('@', StringComparison.Ordinal);
        return at <= 0 ? "***" : email[0] + "***" + email[at..];
    }
}
