using Skeleton.BuildingBlocks;
using Skeleton.Modules.Platform.Contracts;

namespace Skeleton.Modules.Platform.Identity;

public sealed record UserDto(Guid Id, string UserName, string DisplayName, string? DisplayNameAr, string? Email, string? Department, string Provider,
    IReadOnlyList<string> Roles, bool IsActive, DateTimeOffset CreatedAt, DateTimeOffset? LastSignInAt);

public sealed record CreateLocalUserRequest(string UserName, string DisplayName, string? DisplayNameAr, string? Email, string? Department, IReadOnlyList<string>? Roles);

/// <summary>The temporary password is shown once to the administrator; the user must change it at first sign-in.</summary>
public sealed record CreatedLocalUserDto(UserDto User, string TemporaryPassword);

public sealed record ChangeOwnPasswordRequest(string? CurrentPassword, string? NewPassword);

public sealed record ConfirmTwoFactorRequest(string? Code);

public enum AdminOutcome { Ok, NotFound, Invalid, Conflict }

public sealed record AdminResult(AdminOutcome Outcome, object? Value = null, string? Code = null, IReadOnlyDictionary<string, string[]>? Errors = null)
{
    public static AdminResult Ok(object? value = null) => new(AdminOutcome.Ok, value);
    public static AdminResult NotFound() => new(AdminOutcome.NotFound, Code: "user.not_found");
    public static AdminResult Invalid(string code) => new(AdminOutcome.Invalid, Code: code);
}

/// <summary>Users screen: list, roles, local accounts (create, reset password, unlock, reset 2FA), enable/disable. Every change is audited.</summary>
public sealed class UserAdministration(
    UserDirectory users, LocalAccountService local, LocalTwoFactorService twoFactor, LocalAccountOptions localOptions, RoleCatalog roles,
    RefreshTokenService refresh, IAuditWriter audit, ICurrentUser actor)
{
    public async Task<PagedResult<UserDto>?> ListAsync(string? search, PageQuery page, CancellationToken ct) =>
        await users.ListAsync(search, page, ct).ConfigureAwait(false) is { } result
            ? new PagedResult<UserDto>([.. result.Items.Select(ToDto)], result.Total, result.Page, result.PageSize)
            : null;

    public async Task<AdminResult> CreateLocalAsync(CreateLocalUserRequest body, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(body);
        if (!localOptions.Enabled) return AdminResult.Invalid("user.local_disabled");
        var password = LocalAccountService.GeneratePassword();
        var (user, errors) = await local.CreateAsync(new NewLocalUser(body.UserName, body.DisplayName, body.DisplayNameAr, body.Email, body.Department,
            body.Roles ?? [RoleNames.Member]), password, mustChangePassword: true, ct).ConfigureAwait(false);
        if (user is null)
            return errors.Contains(LocalAccountErrors.UserNameTaken)
                ? new AdminResult(AdminOutcome.Conflict, Code: LocalAccountErrors.UserNameTaken)
                : new AdminResult(AdminOutcome.Invalid, Code: "validation", Errors: new Dictionary<string, string[]> { ["user"] = [.. errors] });
        await AuditAsync("user.created", user.UserName, $"provider=local; roles={string.Join(',', user.Roles)}", ct).ConfigureAwait(false);
        return AdminResult.Ok(new CreatedLocalUserDto(ToDto(user), password));
    }

    public async Task<AdminResult> SetRolesAsync(Guid id, IReadOnlyList<string> newRoles, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(newRoles);
        if (newRoles.Any(r => !roles.Exists(r))) return AdminResult.Invalid(LocalAccountErrors.UnknownRole);
        if (id == actor.UserId && !newRoles.Contains(RoleNames.PlatformAdmin, StringComparer.Ordinal)
            && (await users.FindAsync(id, ct).ConfigureAwait(false))?.Roles.Contains(RoleNames.PlatformAdmin) == true)
            return AdminResult.Invalid("user.cannot_remove_own_admin");
        if (await users.SetRolesAsync(id, newRoles, ct).ConfigureAwait(false) is not { } user) return AdminResult.NotFound();
        await AuditAsync("user.roles_changed", user.UserName, $"roles={string.Join(',', newRoles)}", ct).ConfigureAwait(false);
        return AdminResult.Ok(ToDto(user));
    }

    public async Task<AdminResult> SetActiveAsync(Guid id, bool active, CancellationToken ct)
    {
        if (id == actor.UserId && !active) return AdminResult.Invalid("user.cannot_disable_self");
        if (await users.SetActiveAsync(id, active, ct).ConfigureAwait(false) is not { } user) return AdminResult.NotFound();
        if (!active) await refresh.RevokeAllAsync(id, ct).ConfigureAwait(false);
        await AuditAsync(active ? "user.enabled" : "user.disabled", user.UserName, null, ct).ConfigureAwait(false);
        return AdminResult.Ok(ToDto(user));
    }

    public async Task<AdminResult> ResetPasswordAsync(Guid id, CancellationToken ct)
    {
        if (await local.FindAsync(id, ct).ConfigureAwait(false) is not { } account) return AdminResult.NotFound();
        var password = LocalAccountService.GeneratePassword();
        await local.SetTemporaryPasswordAsync(id, password, ct).ConfigureAwait(false);
        await refresh.RevokeAllAsync(id, ct).ConfigureAwait(false);
        await AuditAsync("user.password_reset", account.User.UserName, null, ct).ConfigureAwait(false);
        return AdminResult.Ok(new { temporaryPassword = password });
    }

    public async Task<AdminResult> UnlockAsync(Guid id, CancellationToken ct)
    {
        if (await local.FindAsync(id, ct).ConfigureAwait(false) is not { } account) return AdminResult.NotFound();
        await local.UnlockAsync(id, ct).ConfigureAwait(false);
        await AuditAsync("user.unlocked", account.User.UserName, null, ct).ConfigureAwait(false);
        return AdminResult.Ok();
    }

    public async Task<AdminResult> ResetTwoFactorAsync(Guid id, CancellationToken ct)
    {
        if (await local.FindAsync(id, ct).ConfigureAwait(false) is not { } account) return AdminResult.NotFound();
        await twoFactor.ResetAsync(id, ct).ConfigureAwait(false);
        await AuditAsync("user.two_factor_reset", account.User.UserName, null, ct).ConfigureAwait(false);
        return AdminResult.Ok();
    }

    /// <summary>Self-service: change one's own local password (every other session ends).</summary>
    public async Task<AdminResult> ChangeOwnPasswordAsync(Guid id, ChangeOwnPasswordRequest body, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(body);
        var errors = await local.ChangePasswordAsync(id, body.CurrentPassword, body.NewPassword, ct).ConfigureAwait(false);
        if (errors.Count > 0)
            return new AdminResult(AdminOutcome.Invalid, Code: AuthErrors.PasswordRejected,
                Errors: errors.GroupBy(e => e == LocalAccountErrors.CurrentPasswordWrong ? "currentPassword" : "newPassword").ToDictionary(g => g.Key, g => g.ToArray()));
        await refresh.RevokeAllAsync(id, ct).ConfigureAwait(false);
        await AuditAsync("auth.password_changed", actor.UserName, "self-service", ct).ConfigureAwait(false);
        return AdminResult.Ok();
    }

    /// <summary>Self-service: start authenticator-app enrolment (optional unless a role requires it).</summary>
    public async Task<AdminResult> StartOwnTwoFactorAsync(Guid id, CancellationToken ct)
    {
        if (!twoFactor.Enabled) return AdminResult.Invalid("two_factor.disabled");
        if (await local.FindAsync(id, ct).ConfigureAwait(false) is not { } account) return AdminResult.NotFound();
        if (account.Credential.TwoFactorEnabled) return new AdminResult(AdminOutcome.Conflict, Code: "two_factor.already_enabled");
        var setup = await twoFactor.StartEnrollmentAsync(account.User, account.Credential, ct).ConfigureAwait(false);
        return AdminResult.Ok(new { authenticatorUri = setup.Uri, authenticatorKey = setup.ManualKey });
    }

    public async Task<AdminResult> ConfirmOwnTwoFactorAsync(Guid id, ConfirmTwoFactorRequest body, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(body);
        if (!twoFactor.Enabled) return AdminResult.Invalid("two_factor.disabled");
        if (await local.FindAsync(id, ct).ConfigureAwait(false) is not { } account) return AdminResult.NotFound();
        if (await twoFactor.CompleteEnrollmentAsync(account.Credential, body.Code, ct).ConfigureAwait(false) is not { } codes)
            return AdminResult.Invalid(AuthErrors.InvalidCode);
        await AuditAsync("auth.two_factor_enrolled", account.User.UserName, "self-service", ct).ConfigureAwait(false);
        return AdminResult.Ok(new { recoveryCodes = codes });
    }

    public static UserDto ToDto(PlatformUser u)
    {
        ArgumentNullException.ThrowIfNull(u);
        return new(u.Id, u.UserName, u.DisplayName, u.DisplayNameAr, u.Email, u.Department, u.Provider, u.Roles, u.IsActive, u.CreatedAt, u.LastSignInAt);
    }

    private Task AuditAsync(string action, string target, string? details, CancellationToken ct) =>
        audit.WriteAsync(new AuditEvent(actor.UserName, AuditActorType.User, action, target, details), ct);
}

/// <summary>Logs e-mails instead of sending them. Replaced by the iauth integration when its notifications feature is on.</summary>
internal sealed class LoggingEmailSender(Microsoft.Extensions.Logging.ILogger<LoggingEmailSender> logger) : IEmailSender
{
    public Task<EmailSendStatus> SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(message);
        Microsoft.Extensions.Logging.LoggerExtensions.LogInformation(logger, "E-mail not sent (no sender configured): to {Count} recipient(s), subject {Subject}",
            message.To.Count, message.Subject);
        return Task.FromResult(EmailSendStatus.Skipped);
    }
}
