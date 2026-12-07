using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Skeleton.BuildingBlocks;
using Skeleton.Modules.Platform.Contracts;
using Skeleton.Modules.Platform.Persistence;

namespace Skeleton.Modules.Platform.Identity;

/// <summary>The signed-in user. <see cref="Provider"/> is <c>local</c> for local accounts (the portal then offers "Change password").</summary>
public sealed record MeDto(Guid Id, string UserName, string DisplayName, string? DisplayNameAr, string? Email, string? Department,
    IReadOnlyList<string> Roles, IReadOnlyList<string> Permissions, IReadOnlyList<string> Amr, string Provider, bool TwoFactorEnabled = false);

/// <summary>Result of one sign-in step. The refresh token is set as a cookie by the endpoint, never returned in the body.</summary>
public sealed record SignInOutcome
{
    public string Status { get; init; } = "Failed";
    public string? StepToken { get; init; }
    public string? AccessToken { get; init; }
    public DateTimeOffset? AccessTokenExpiresAt { get; init; }
    public MeDto? User { get; init; }
    public string? BrowserBindCode { get; init; }
    public string? CodeDestination { get; init; }
    public string? AuthenticatorUri { get; init; }
    public string? AuthenticatorKey { get; init; }
    public IReadOnlyList<string>? RecoveryCodes { get; init; }
    public string? RefreshToken { get; init; }
    public DateTimeOffset? RefreshTokenExpiresAt { get; init; }
    public string? ErrorCode { get; init; }
    public int ErrorStatus { get; init; }
    public IReadOnlyDictionary<string, string[]>? Errors { get; init; }
    public DateTimeOffset? RetryAt { get; init; }

    public bool IsError => ErrorCode is not null;

    public static SignInOutcome Error(string code, int status) => new() { ErrorCode = code, ErrorStatus = status };
}

public static class AuthErrors
{
    public const string InvalidCredentials = "auth.invalid_credentials";
    public const string InvalidCode = "auth.invalid_code";
    public const string StepExpired = "auth.step_expired";
    public const string ProviderUnavailable = "auth.provider_unavailable";
    public const string SessionExpired = "auth.session_expired";
    public const string SsoUnavailable = "auth.sso_unavailable";
    public const string AccountDisabled = "auth.account_disabled";
    public const string UnknownProvider = "auth.unknown_provider";
    public const string LockedOut = "auth.locked_out";
    public const string PasswordRejected = "auth.password_rejected";
}

/// <summary>Sign-in statuses the portal reacts to.</summary>
public static class SignInSteps
{
    public const string Succeeded = "Succeeded";

    /// <summary>External provider sent a one-time code (e.g. iauth OTP by e-mail).</summary>
    public const string CodeRequired = "CodeRequired";
    public const string PasswordChange = "PasswordChangeRequired";
    public const string TwoFactor = "TwoFactorRequired";
    public const string TwoFactorEnrollment = "TwoFactorEnrollmentRequired";
}

/// <summary>
/// Sign-in orchestration (same flow as DMP and SDLC). Two kinds of account:
/// an external provider (iauth...) proves identity (password → OTP, or SSO code) and the platform provisions the user; or a local account
/// checked by the platform (password with lockout → required password change → optional TOTP). Either way the platform issues its own
/// access token and a rotating refresh cookie.
/// </summary>
public sealed class SignInService(
    IEnumerable<IExternalIdentityProvider> providers, IdentityOptions options, UserDirectory users, TokenService tokens, RefreshTokenService refresh,
    LocalAccountService localAccounts, LocalTwoFactorService twoFactor, LocalAccountOptions localOptions, RoleCatalog roles, IAuditWriter audit,
    TimeProvider time, ILogger<SignInService> logger)
{
    public IReadOnlyList<IExternalIdentityProvider> Providers { get; } = [.. providers];

    public LocalAccountOptions Local => localOptions;

    public async Task<SignInOutcome> PasswordAsync(string? providerName, string? userName, string? password, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(userName) || string.IsNullOrEmpty(password))
            return SignInOutcome.Error(AuthErrors.InvalidCredentials, StatusCodes.Status401Unauthorized);
        if (IsLocal(providerName)) return await LocalPasswordAsync(userName, password, ct).ConfigureAwait(false);
        if (Find(providerName) is not { } provider)
            return SignInOutcome.Error(AuthErrors.UnknownProvider, StatusCodes.Status400BadRequest);

        var result = await provider.PasswordAsync(userName.Trim(), password, ct).ConfigureAwait(false);
        return await ContinueAsync(provider, result, ct).ConfigureAwait(false);
    }

    public async Task<SignInOutcome> VerifyCodeAsync(string? stepToken, string? code, CancellationToken ct)
    {
        if (await tokens.ReadLocalStepTokenAsync(stepToken).ConfigureAwait(false) is { } local)
            return await LocalVerifyAsync(local, code, ct).ConfigureAwait(false);

        var pending = await tokens.ReadStepTokenAsync(stepToken).ConfigureAwait(false);
        if (pending is null || Find(pending.Provider) is not { } provider)
            return SignInOutcome.Error(AuthErrors.StepExpired, StatusCodes.Status401Unauthorized);
        if (string.IsNullOrWhiteSpace(code))
            return SignInOutcome.Error(AuthErrors.InvalidCode, StatusCodes.Status401Unauthorized);

        var result = await provider.VerifyCodeAsync(pending, code.Trim(), ct).ConfigureAwait(false);
        return result.Status switch
        {
            ExternalSignInStatus.Succeeded => await CompleteAsync(provider, result, ct).ConfigureAwait(false),
            ExternalSignInStatus.Unavailable => SignInOutcome.Error(AuthErrors.ProviderUnavailable, StatusCodes.Status503ServiceUnavailable),
            _ => SignInOutcome.Error(AuthErrors.InvalidCode, StatusCodes.Status401Unauthorized)
        };
    }

    public async Task<SignInOutcome> ResendCodeAsync(string? stepToken, CancellationToken ct)
    {
        var pending = await tokens.ReadStepTokenAsync(stepToken).ConfigureAwait(false);
        if (pending is null || Find(pending.Provider) is not { } provider)
            return SignInOutcome.Error(AuthErrors.StepExpired, StatusCodes.Status401Unauthorized);
        var sent = await provider.SendCodeAsync(pending, resend: true, ct).ConfigureAwait(false);
        return sent.Status == ExternalSignInStatus.CodeRequired
            ? new SignInOutcome { Status = SignInSteps.CodeRequired, StepToken = stepToken, CodeDestination = sent.CodeDestination }
            : SignInOutcome.Error(AuthErrors.ProviderUnavailable, StatusCodes.Status503ServiceUnavailable);
    }

    public async Task<SignInOutcome> SsoAsync(string? providerName, string? code, CancellationToken ct)
    {
        if (Find(providerName) is not { SupportsSso: true } provider || string.IsNullOrWhiteSpace(code))
            return SignInOutcome.Error(AuthErrors.SsoUnavailable, StatusCodes.Status400BadRequest);
        var result = await provider.RedeemSsoAsync(code, ct).ConfigureAwait(false);
        return result.Status == ExternalSignInStatus.Invalid
            ? SignInOutcome.Error(AuthErrors.SsoUnavailable, StatusCodes.Status401Unauthorized)
            : await ContinueAsync(provider, result, ct).ConfigureAwait(false);
    }

    /// <summary>The password-change step of a local sign-in: checks the current password again, applies the policy, then continues.</summary>
    public async Task<SignInOutcome> ChangePasswordAsync(string? stepToken, string? currentPassword, string? newPassword, CancellationToken ct)
    {
        var step = await tokens.ReadLocalStepTokenAsync(stepToken).ConfigureAwait(false);
        if (step is not { Step: SignInSteps.PasswordChange } || await localAccounts.FindAsync(step.UserId, ct).ConfigureAwait(false) is not { } account
            || account.Credential.PasswordChangedAt.UtcTicks != step.Stamp)
            return SignInOutcome.Error(AuthErrors.StepExpired, StatusCodes.Status401Unauthorized);

        var errors = await localAccounts.ChangePasswordAsync(step.UserId, currentPassword, newPassword, ct).ConfigureAwait(false);
        if (errors.Count > 0)
            return SignInOutcome.Error(AuthErrors.PasswordRejected, StatusCodes.Status400BadRequest) with
            {
                Errors = errors.GroupBy(e => e == LocalAccountErrors.CurrentPasswordWrong ? "currentPassword" : "newPassword").ToDictionary(g => g.Key, g => g.ToArray())
            };

        await refresh.RevokeAllAsync(step.UserId, ct).ConfigureAwait(false);
        await AuditAsync(account.User.UserName, "auth.password_changed", "provider=local; at sign-in", ct).ConfigureAwait(false);
        return await localAccounts.FindAsync(step.UserId, ct).ConfigureAwait(false) is { } changed
            ? await NextLocalStepAsync(changed.User, changed.Credential, step.Amr, ct).ConfigureAwait(false)
            : SignInOutcome.Error(AuthErrors.StepExpired, StatusCodes.Status401Unauthorized);
    }

    public async Task<SignInOutcome> RefreshAsync(string? refreshToken, CancellationToken ct)
    {
        if (await refresh.RotateAsync(refreshToken, ct).ConfigureAwait(false) is not { } rotated)
            return SignInOutcome.Error(AuthErrors.SessionExpired, StatusCodes.Status401Unauthorized);
        if (await users.FindAsync(rotated.UserId, ct).ConfigureAwait(false) is not { IsActive: true } user)
            return SignInOutcome.Error(AuthErrors.SessionExpired, StatusCodes.Status401Unauthorized);

        var (access, expires) = tokens.IssueAccessToken(user, rotated.Amr);
        return new SignInOutcome
        {
            Status = SignInSteps.Succeeded, AccessToken = access, AccessTokenExpiresAt = expires, User = await ToMeAsync(user, rotated.Amr, ct).ConfigureAwait(false),
            RefreshToken = rotated.Token, RefreshTokenExpiresAt = rotated.ExpiresAt
        };
    }

    public Task LogoutAsync(string? refreshToken, CancellationToken ct) => refresh.RevokeAsync(refreshToken, ct);

    public async Task<MeDto?> MeAsync(Guid userId, IReadOnlyList<string> amr, CancellationToken ct) =>
        await users.FindAsync(userId, ct).ConfigureAwait(false) is { IsActive: true } user ? await ToMeAsync(user, amr, ct).ConfigureAwait(false) : null;

    private async Task<MeDto> ToMeAsync(PlatformUser user, IReadOnlyList<string> amr, CancellationToken ct)
    {
        var twoFactorOn = user.Provider == LocalAccountOptions.ProviderName
            && await localAccounts.FindAsync(user.Id, ct).ConfigureAwait(false) is { Credential.TwoFactorEnabled: true };
        return new MeDto(user.Id, user.UserName, user.DisplayName, user.DisplayNameAr, user.Email, user.Department, user.Roles,
            roles.PermissionsOf(user.Roles), amr, user.Provider, twoFactorOn);
    }

    private async Task<SignInOutcome> ContinueAsync(IExternalIdentityProvider provider, ExternalSignInResult result, CancellationToken ct)
    {
        switch (result.Status)
        {
            case ExternalSignInStatus.Succeeded:
                return await CompleteAsync(provider, result, ct).ConfigureAwait(false);
            case ExternalSignInStatus.CodeRequired when result.Pending is not null:
                var sent = await provider.SendCodeAsync(result.Pending, resend: false, ct).ConfigureAwait(false);
                return sent.Status == ExternalSignInStatus.CodeRequired
                    ? new SignInOutcome { Status = SignInSteps.CodeRequired, StepToken = tokens.IssueStepToken(result.Pending), CodeDestination = sent.CodeDestination }
                    : SignInOutcome.Error(AuthErrors.ProviderUnavailable, StatusCodes.Status503ServiceUnavailable);
            case ExternalSignInStatus.Unavailable:
                logger.LogWarning("Identity provider {Provider} unavailable: {Message}", provider.Name, result.Message);
                return SignInOutcome.Error(AuthErrors.ProviderUnavailable, StatusCodes.Status503ServiceUnavailable);
            default:
                logger.LogInformation("Sign-in rejected by {Provider}: {Message}", provider.Name, result.Message);
                return SignInOutcome.Error(AuthErrors.InvalidCredentials, StatusCodes.Status401Unauthorized);
        }
    }

    private async Task<SignInOutcome> CompleteAsync(IExternalIdentityProvider provider, ExternalSignInResult result, CancellationToken ct)
    {
        if (result.Identity is not { IsActive: true } identity)
            return SignInOutcome.Error(AuthErrors.AccountDisabled, StatusCodes.Status403Forbidden);

        var user = await users.UpsertFromExternalAsync(provider.Name, identity, ct).ConfigureAwait(false);
        if (!user.IsActive) return SignInOutcome.Error(AuthErrors.AccountDisabled, StatusCodes.Status403Forbidden);

        var done = await IssueAsync(user, result.AuthMethods, ct).ConfigureAwait(false);
        await AuditAsync(user.UserName, "auth.signed_in", $"provider={provider.Name}; amr={string.Join(',', result.AuthMethods)}", ct).ConfigureAwait(false);
        return done with { BrowserBindCode = result.BrowserBindCode };
    }

    private bool IsLocal(string? providerName) =>
        localOptions.Enabled && string.Equals(string.IsNullOrWhiteSpace(providerName) ? options.DefaultProvider : providerName,
            LocalAccountOptions.ProviderName, StringComparison.OrdinalIgnoreCase);

    private async Task<SignInOutcome> LocalPasswordAsync(string userName, string password, CancellationToken ct)
    {
        var check = await localAccounts.CheckPasswordAsync(userName, password, ct).ConfigureAwait(false);
        switch (check.Status)
        {
            case LocalSignInStatus.LockedOut:
                await AuditAsync(check.User!.UserName, "auth.locked_out", $"provider=local; until={check.LockedUntil:O}", ct).ConfigureAwait(false);
                return SignInOutcome.Error(AuthErrors.LockedOut, StatusCodes.Status423Locked) with { RetryAt = check.LockedUntil };
            case LocalSignInStatus.Invalid:
                if (check.User is { } known) await AuditAsync(known.UserName, "auth.sign_in_failed", "provider=local", ct).ConfigureAwait(false);
                return SignInOutcome.Error(AuthErrors.InvalidCredentials, StatusCodes.Status401Unauthorized);
            case LocalSignInStatus.Disabled:
                return SignInOutcome.Error(AuthErrors.AccountDisabled, StatusCodes.Status403Forbidden);
        }

        var (user, credential) = (check.User!, check.Credential!);
        IReadOnlyList<string> amr = [AuthMethods.Password];
        if (localAccounts.NeedsNewPassword(credential))
            return new SignInOutcome
            {
                Status = SignInSteps.PasswordChange,
                StepToken = tokens.IssueLocalStepToken(new LocalSignInStep(user.Id, SignInSteps.PasswordChange, amr, credential.PasswordChangedAt.UtcTicks))
            };
        return await NextLocalStepAsync(user, credential, amr, ct).ConfigureAwait(false);
    }

    /// <summary>After the password (and any required change): the second factor, its enrolment, or signed in.</summary>
    private async Task<SignInOutcome> NextLocalStepAsync(PlatformUser user, LocalCredentialRow credential, IReadOnlyList<string> amr, CancellationToken ct)
    {
        var stamp = credential.PasswordChangedAt.UtcTicks;
        if (twoFactor.Enabled && credential.TwoFactorEnabled)
            return new SignInOutcome
            {
                Status = SignInSteps.TwoFactor,
                StepToken = tokens.IssueLocalStepToken(new LocalSignInStep(user.Id, SignInSteps.TwoFactor, amr, stamp))
            };

        if (!twoFactor.IsRequired(user)) return await CompleteLocalAsync(user, amr, ct).ConfigureAwait(false);

        var setup = await twoFactor.StartEnrollmentAsync(user, credential, ct).ConfigureAwait(false);
        return new SignInOutcome
        {
            Status = SignInSteps.TwoFactorEnrollment,
            StepToken = tokens.IssueLocalStepToken(new LocalSignInStep(user.Id, SignInSteps.TwoFactorEnrollment, amr, stamp)),
            AuthenticatorUri = setup.Uri,
            AuthenticatorKey = setup.ManualKey
        };
    }

    private async Task<SignInOutcome> LocalVerifyAsync(LocalSignInStep step, string? code, CancellationToken ct)
    {
        if (step.Step is not (SignInSteps.TwoFactor or SignInSteps.TwoFactorEnrollment) || !twoFactor.Enabled
            || await localAccounts.FindAsync(step.UserId, ct).ConfigureAwait(false) is not { } account
            || account.Credential.PasswordChangedAt.UtcTicks != step.Stamp)
            return SignInOutcome.Error(AuthErrors.StepExpired, StatusCodes.Status401Unauthorized);

        var (user, credential) = account;
        if (credential.LockoutEnd > time.GetUtcNow())
            return SignInOutcome.Error(AuthErrors.LockedOut, StatusCodes.Status423Locked) with { RetryAt = credential.LockoutEnd };
        if (!user.IsActive) return SignInOutcome.Error(AuthErrors.AccountDisabled, StatusCodes.Status403Forbidden);

        IReadOnlyList<string> amr = [.. step.Amr.Union([AuthMethods.Otp])];
        if (step.Step == SignInSteps.TwoFactorEnrollment)
        {
            if (await twoFactor.CompleteEnrollmentAsync(credential, code, ct).ConfigureAwait(false) is not { } recoveryCodes)
                return await WrongCodeAsync(user, credential, ct).ConfigureAwait(false);
            await AuditAsync(user.UserName, "auth.two_factor_enrolled", "provider=local", ct).ConfigureAwait(false);
            var done = await CompleteLocalAsync(user, amr, ct).ConfigureAwait(false);
            return done.IsError ? done : done with { RecoveryCodes = recoveryCodes };
        }

        switch (await twoFactor.VerifyAsync(credential, code, ct).ConfigureAwait(false))
        {
            case TwoFactorCheck.Invalid:
                return await WrongCodeAsync(user, credential, ct).ConfigureAwait(false);
            case TwoFactorCheck.RecoveryCode:
                await AuditAsync(user.UserName, "auth.recovery_code_used", "provider=local", ct).ConfigureAwait(false);
                break;
        }

        await localAccounts.RecordSecondFactorSuccessAsync(credential, ct).ConfigureAwait(false);
        return await CompleteLocalAsync(user, amr, ct).ConfigureAwait(false);
    }

    private async Task<SignInOutcome> WrongCodeAsync(PlatformUser user, LocalCredentialRow credential, CancellationToken ct)
    {
        await localAccounts.RecordFailedAttemptAsync(credential, ct).ConfigureAwait(false);
        if (credential.LockoutEnd > time.GetUtcNow())
        {
            await AuditAsync(user.UserName, "auth.locked_out", "provider=local; second factor", ct).ConfigureAwait(false);
            return SignInOutcome.Error(AuthErrors.LockedOut, StatusCodes.Status423Locked) with { RetryAt = credential.LockoutEnd };
        }

        await AuditAsync(user.UserName, "auth.sign_in_failed", "provider=local; wrong second-factor code", ct).ConfigureAwait(false);
        return SignInOutcome.Error(AuthErrors.InvalidCode, StatusCodes.Status401Unauthorized);
    }

    private async Task<SignInOutcome> CompleteLocalAsync(PlatformUser user, IReadOnlyList<string> amr, CancellationToken ct)
    {
        if (!user.IsActive) return SignInOutcome.Error(AuthErrors.AccountDisabled, StatusCodes.Status403Forbidden);
        var done = await IssueAsync(user, amr, ct).ConfigureAwait(false);
        await AuditAsync(user.UserName, "auth.signed_in", $"provider=local; amr={string.Join(',', amr)}", ct).ConfigureAwait(false);
        return done;
    }

    private async Task<SignInOutcome> IssueAsync(PlatformUser user, IReadOnlyList<string> amr, CancellationToken ct)
    {
        var (access, expires) = tokens.IssueAccessToken(user, amr);
        var (refreshToken, refreshExpires) = await refresh.IssueAsync(user.Id, amr, ct).ConfigureAwait(false);
        return new SignInOutcome
        {
            Status = SignInSteps.Succeeded, AccessToken = access, AccessTokenExpiresAt = expires, User = await ToMeAsync(user, amr, ct).ConfigureAwait(false),
            RefreshToken = refreshToken, RefreshTokenExpiresAt = refreshExpires
        };
    }

    private Task AuditAsync(string actor, string action, string details, CancellationToken ct) =>
        audit.WriteAsync(new AuditEvent(actor, AuditActorType.User, action, null, details), ct);

    private IExternalIdentityProvider? Find(string? name)
    {
        var wanted = string.IsNullOrWhiteSpace(name) ? options.DefaultProvider : name;
        return Providers.FirstOrDefault(p => string.Equals(p.Name, wanted, StringComparison.OrdinalIgnoreCase));
    }
}
