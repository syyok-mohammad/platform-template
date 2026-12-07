using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Skeleton.Modules.Platform.Persistence;

namespace Skeleton.Modules.Platform.Identity;

public sealed record AuthenticatorSetup(string Uri, string ManualKey);

public enum TwoFactorCheck { Invalid, Totp, RecoveryCode }

/// <summary>
/// Authenticator-app (TOTP) second factor for local accounts. The key is encrypted with ASP.NET Data Protection; recovery codes are stored
/// as SHA-256 hashes and work once; a TOTP code works once. Switched off entirely by <c>Identity:Local:TwoFactor:Enabled=false</c>.
/// </summary>
public sealed class LocalTwoFactorService(PlatformDbContext db, LocalAccountOptions options, IDataProtectionProvider dataProtection, TimeProvider time)
{
    public const int RecoveryCodeCount = 10;
    private const string RecoveryAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
    private readonly IDataProtector _protector = dataProtection.CreateProtector("Skeleton.LocalAccounts.AuthenticatorKey.v1");

    public bool Enabled => options.TwoFactor.Enabled;

    public bool IsRequired(PlatformUser user) =>
        Enabled && user.Roles.Any(r => options.TwoFactor.RequireForRoles.Contains(r, StringComparer.Ordinal));

    /// <summary>Starts (or resumes) enrolment. A pending key is reused, so a QR code scanned before an interrupted sign-in keeps working.</summary>
    public async Task<AuthenticatorSetup> StartEnrollmentAsync(PlatformUser user, LocalCredentialRow credential, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(user);
        ArgumentNullException.ThrowIfNull(credential);
        byte[] key;
        if (credential is { TwoFactorEnabled: false, AuthenticatorKey: { } pending } && TryUnprotect(pending) is { } existing)
        {
            key = existing;
        }
        else
        {
            key = Totp.NewKey();
            credential.AuthenticatorKey = _protector.Protect(Base32.Encode(key));
            credential.TwoFactorEnabled = false;
            credential.LastTotpStep = null;
            db.RecoveryCodes.RemoveRange(db.RecoveryCodes.Where(r => r.UserId == user.Id));
            await db.SaveChangesAsync(ct).ConfigureAwait(false);
        }

        var manual = Base32.Encode(key);
        return new AuthenticatorSetup(Totp.Uri(options.TwoFactor.Issuer, user.UserName, key),
            string.Join(' ', Enumerable.Range(0, (manual.Length + 3) / 4).Select(i => manual.Substring(i * 4, Math.Min(4, manual.Length - i * 4)))));
    }

    /// <summary>Confirms enrolment with a first code. Returns the recovery codes (shown once), or null when the code is wrong.</summary>
    public async Task<IReadOnlyList<string>?> CompleteEnrollmentAsync(LocalCredentialRow credential, string? code, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(credential);
        if (credential.AuthenticatorKey is not { } stored || TryUnprotect(stored) is not { } key) return null;
        if (!Accept(credential, key, Normalize(code))) return null;

        var codes = Enumerable.Range(0, RecoveryCodeCount).Select(_ => NewRecoveryCode()).ToList();
        db.RecoveryCodes.RemoveRange(db.RecoveryCodes.Where(r => r.UserId == credential.UserId));
        db.RecoveryCodes.AddRange(codes.Select(c => new RecoveryCodeRow { UserId = credential.UserId, CodeHash = HashRecoveryCode(c) }));
        credential.TwoFactorEnabled = true;
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return codes;
    }

    /// <summary>Checks a sign-in code: a TOTP code (6 digits) or one of the recovery codes.</summary>
    public async Task<TwoFactorCheck> VerifyAsync(LocalCredentialRow credential, string? code, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(credential);
        if (!credential.TwoFactorEnabled || credential.AuthenticatorKey is not { } stored) return TwoFactorCheck.Invalid;
        var normalized = Normalize(code);
        if (normalized.Length == Totp.Digits)
        {
            if (TryUnprotect(stored) is not { } key || !Accept(credential, key, normalized)) return TwoFactorCheck.Invalid;
            await db.SaveChangesAsync(ct).ConfigureAwait(false);
            return TwoFactorCheck.Totp;
        }

        var hash = HashRecoveryCode(normalized);
        var row = await db.RecoveryCodes.FirstOrDefaultAsync(r => r.UserId == credential.UserId && r.CodeHash == hash, ct).ConfigureAwait(false);
        if (row is null) return TwoFactorCheck.Invalid;
        db.RecoveryCodes.Remove(row);
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return TwoFactorCheck.RecoveryCode;
    }

    public async Task ResetAsync(Guid userId, CancellationToken ct)
    {
        if (await db.LocalCredentials.FirstOrDefaultAsync(c => c.UserId == userId, ct).ConfigureAwait(false) is not { } credential) return;
        credential.TwoFactorEnabled = false;
        credential.AuthenticatorKey = null;
        credential.LastTotpStep = null;
        db.RecoveryCodes.RemoveRange(db.RecoveryCodes.Where(r => r.UserId == userId));
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
    }

    /// <summary>A code is accepted only for a time step later than the last accepted one (each code works once).</summary>
    private bool Accept(LocalCredentialRow credential, byte[] key, string code)
    {
        if (Totp.Match(key, code, time.GetUtcNow()) is not { } step || step <= (credential.LastTotpStep ?? long.MinValue)) return false;
        credential.LastTotpStep = step;
        return true;
    }

    public static string HashRecoveryCode(string code) =>
        Convert.ToHexString(SHA256.HashData(Encoding.ASCII.GetBytes(Normalize(code).ToUpperInvariant())));

    private static string NewRecoveryCode()
    {
        var chars = Enumerable.Range(0, 10).Select(_ => RecoveryAlphabet[RandomNumberGenerator.GetInt32(RecoveryAlphabet.Length)]).ToArray();
        return $"{new string(chars, 0, 5)}-{new string(chars, 5, 5)}";
    }

    private static string Normalize(string? code) =>
        (code ?? "").Replace(" ", "", StringComparison.Ordinal).Replace("-", "", StringComparison.Ordinal).Trim();

    private byte[]? TryUnprotect(string stored)
    {
        try
        {
            return Base32.Decode(_protector.Unprotect(stored));
        }
        catch (CryptographicException)
        {
            return null;
        }
    }
}
