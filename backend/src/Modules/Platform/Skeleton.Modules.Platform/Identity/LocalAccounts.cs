using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Skeleton.BuildingBlocks;
using Skeleton.Modules.Platform.Persistence;

namespace Skeleton.Modules.Platform.Identity;

/// <summary>Error codes of password and account validation (the portal translates them).</summary>
public static class LocalAccountErrors
{
    public const string PasswordTooShort = "password.too_short";
    public const string PasswordClasses = "password.character_classes";
    public const string PasswordContainsUserName = "password.contains_user_name";
    public const string PasswordCommon = "password.common";
    public const string PasswordReused = "password.reused";
    public const string CurrentPasswordWrong = "password.current_wrong";
    public const string UserNameInvalid = "user.name_invalid";
    public const string UserNameTaken = "user.name_taken";
    public const string DisplayNameRequired = "user.display_name_required";
    public const string UnknownRole = "user.unknown_role";
}

/// <summary>Minimum length, N of 4 character classes, no user name inside, not a common password (or a variant), not recently used.</summary>
public sealed class LocalPasswordPolicy(LocalAccountOptions options)
{
    private static readonly HashSet<string> Common = new(StringComparer.OrdinalIgnoreCase)
    {
        "password", "passw0rd", "p@ssw0rd", "qwerty", "qwertyuiop", "123456", "12345678", "123456789", "1234567890", "letmein", "welcome",
        "admin", "administrator", "changeme", "iloveyou", "monkey", "dragon", "football", "abc123", "111111", "000000", "trustno1",
        "sunshine", "master", "superman", "azerty", "1q2w3e4r", "zaq12wsx", "platform"
    };

    private static readonly HashSet<string> CommonNormalized = [.. Common.Select(Normalize).Where(n => n.Length > 0)];

    public object Describe() => new { options.MinimumLength, options.RequiredCharacterClasses, options.PasswordHistory };

    public IReadOnlyList<string> Validate(string userName, string? password, IEnumerable<string> recentHashes, IPasswordHasher<LocalAccountKey> hasher)
    {
        ArgumentNullException.ThrowIfNull(userName);
        ArgumentNullException.ThrowIfNull(hasher);
        var errors = new List<string>();
        if (string.IsNullOrEmpty(password) || password.Length < options.MinimumLength) errors.Add(LocalAccountErrors.PasswordTooShort);
        password ??= "";
        var classes = new[] { password.Any(char.IsUpper), password.Any(char.IsLower), password.Any(char.IsDigit), password.Any(c => !char.IsLetterOrDigit(c)) }
            .Count(x => x);
        if (classes < options.RequiredCharacterClasses) errors.Add(LocalAccountErrors.PasswordClasses);
        if (userName.Length >= 3 && password.Contains(userName, StringComparison.OrdinalIgnoreCase)) errors.Add(LocalAccountErrors.PasswordContainsUserName);
        if (password.Length > 0 && (Common.Contains(password) || CommonNormalized.Contains(Normalize(password)))) errors.Add(LocalAccountErrors.PasswordCommon);
        if (password.Length > 0 && recentHashes.Any(h => hasher.VerifyHashedPassword(LocalAccountKey.Instance, h, password) != PasswordVerificationResult.Failed))
            errors.Add(LocalAccountErrors.PasswordReused);
        return errors;
    }

    /// <summary>Lower case, trailing digits and symbols removed ("Word2026!"), look-alike characters mapped, letters only.</summary>
    internal static string Normalize(string password)
    {
        var lower = password.ToLowerInvariant();
        var end = lower.Length;
        while (end > 0 && !char.IsLetter(lower[end - 1]) && lower[end - 1] is not ('@' or '$')) end--;
        while (end > 0 && char.IsDigit(lower[end - 1])) end--;
        return new string([.. lower[..end].Select(c => c switch
        {
            '@' or '4' => 'a',
            '0' => 'o',
            '1' or '!' => 'i',
            '3' => 'e',
            '$' or '5' => 's',
            '7' => 't',
            _ => c
        }).Where(char.IsLetter)]);
    }
}

/// <summary>The "user" handed to ASP.NET Core's password hasher (PBKDF2 with a per-hash salt), which does not use it.</summary>
public sealed class LocalAccountKey
{
    public static readonly LocalAccountKey Instance = new();
}

public enum LocalSignInStatus { Succeeded, Invalid, LockedOut, Disabled }

public sealed record LocalSignInCheck(LocalSignInStatus Status, PlatformUser? User = null, LocalCredentialRow? Credential = null, DateTimeOffset? LockedUntil = null);

public sealed record NewLocalUser(string UserName, string DisplayName, string? DisplayNameAr, string? Email, string? Department, IReadOnlyList<string> Roles);

/// <summary>Creates local accounts, checks their passwords (with lockout) and changes them (with the policy and the history).</summary>
public sealed partial class LocalAccountService(
    PlatformDbContext db, LocalAccountOptions options, LocalPasswordPolicy policy, IPasswordHasher<LocalAccountKey> hasher, RoleCatalog roles, TimeProvider time)
{
    private static readonly Lazy<string> DummyHash = new(() => new PasswordHasher<LocalAccountKey>().HashPassword(LocalAccountKey.Instance, GeneratePassword()));

    public async Task<(PlatformUser? User, IReadOnlyList<string> Errors)> CreateAsync(NewLocalUser user, string password, bool mustChangePassword, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(user);
        var errors = new List<string>();
        var userName = user.UserName?.Trim().ToLowerInvariant() ?? "";
        if (!UserNamePattern().IsMatch(userName)) errors.Add(LocalAccountErrors.UserNameInvalid);
        if (string.IsNullOrWhiteSpace(user.DisplayName)) errors.Add(LocalAccountErrors.DisplayNameRequired);
        if (user.Roles.Any(r => !roles.Exists(r))) errors.Add(LocalAccountErrors.UnknownRole);
        errors.AddRange(policy.Validate(userName, password, [], hasher));
        if (errors.Count == 0 && await db.Users.AnyAsync(u => u.UserName == userName, ct).ConfigureAwait(false)) errors.Add(LocalAccountErrors.UserNameTaken);
        if (errors.Count > 0) return (null, errors);

        var now = time.GetUtcNow();
        var hash = hasher.HashPassword(LocalAccountKey.Instance, password);
        var row = new UserRow
        {
            Id = Guid.NewGuid(), Provider = LocalAccountOptions.ProviderName, Subject = userName, UserName = userName, Email = user.Email,
            DisplayName = user.DisplayName.Trim(), DisplayNameAr = user.DisplayNameAr, Department = user.Department,
            Roles = string.Join(',', user.Roles.Distinct(StringComparer.Ordinal)), CreatedAt = now
        };
        db.Users.Add(row);
        db.LocalCredentials.Add(new LocalCredentialRow { UserId = row.Id, PasswordHash = hash, MustChangePassword = mustChangePassword, PasswordChangedAt = now });
        db.PasswordHistory.Add(new PasswordHistoryRow { UserId = row.Id, PasswordHash = hash, CreatedAt = now });
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return (PlatformUser.From(row), []);
    }

    public async Task<(PlatformUser User, LocalCredentialRow Credential)?> FindAsync(Guid userId, CancellationToken ct)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId && u.Provider == LocalAccountOptions.ProviderName, ct).ConfigureAwait(false);
        var credential = user is null ? null : await db.LocalCredentials.FirstOrDefaultAsync(c => c.UserId == userId, ct).ConfigureAwait(false);
        return user is null || credential is null ? null : (PlatformUser.From(user), credential);
    }

    public Task<bool> AnyAsync(CancellationToken ct) => db.LocalCredentials.AnyAsync(ct);

    /// <summary>Checks a password. A wrong one counts towards the lockout; a locked account is refused even with the right password.</summary>
    public async Task<LocalSignInCheck> CheckPasswordAsync(string userName, string password, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(userName);
        var now = time.GetUtcNow();
        var name = userName.Trim().ToLowerInvariant();
        var user = await db.Users.FirstOrDefaultAsync(u => u.UserName == name && u.Provider == LocalAccountOptions.ProviderName, ct).ConfigureAwait(false);
        var credential = user is null ? null : await db.LocalCredentials.FirstOrDefaultAsync(c => c.UserId == user.Id, ct).ConfigureAwait(false);
        if (user is null || credential is null)
        {
            hasher.VerifyHashedPassword(LocalAccountKey.Instance, DummyHash.Value, password); // same timing for unknown names
            return new LocalSignInCheck(LocalSignInStatus.Invalid);
        }

        var platformUser = PlatformUser.From(user);
        if (credential.LockoutEnd > now) return new LocalSignInCheck(LocalSignInStatus.LockedOut, platformUser, credential, credential.LockoutEnd);

        var verified = hasher.VerifyHashedPassword(LocalAccountKey.Instance, credential.PasswordHash, password);
        if (verified == PasswordVerificationResult.Failed)
        {
            await RecordFailedAttemptAsync(credential, ct).ConfigureAwait(false);
            return credential.LockoutEnd > now
                ? new LocalSignInCheck(LocalSignInStatus.LockedOut, platformUser, credential, credential.LockoutEnd)
                : new LocalSignInCheck(LocalSignInStatus.Invalid, platformUser, credential);
        }

        // Disabled is reported only after the right password, so it does not reveal which accounts exist.
        if (!user.IsActive) return new LocalSignInCheck(LocalSignInStatus.Disabled, platformUser, credential);

        if (verified == PasswordVerificationResult.SuccessRehashNeeded) credential.PasswordHash = hasher.HashPassword(LocalAccountKey.Instance, password);
        credential.AccessFailedCount = 0;
        credential.LockoutEnd = null;
        user.LastSignInAt = now;
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return new LocalSignInCheck(LocalSignInStatus.Succeeded, platformUser, credential);
    }

    public async Task RecordFailedAttemptAsync(LocalCredentialRow credential, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(credential);
        credential.AccessFailedCount++;
        if (credential.AccessFailedCount >= options.MaxFailedAttempts)
        {
            credential.LockoutEnd = time.GetUtcNow().AddMinutes(options.LockoutMinutes);
            credential.AccessFailedCount = 0;
        }

        await db.SaveChangesAsync(ct).ConfigureAwait(false);
    }

    public async Task RecordSecondFactorSuccessAsync(LocalCredentialRow credential, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(credential);
        credential.AccessFailedCount = 0;
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
    }

    /// <summary>True when the user must set a new password first (first sign-in, admin reset, expiry).</summary>
    public bool NeedsNewPassword(LocalCredentialRow credential) =>
        credential.MustChangePassword
        || (options.PasswordExpiryDays > 0 && credential.PasswordChangedAt.AddDays(options.PasswordExpiryDays) <= time.GetUtcNow());

    /// <summary>Changes the password after checking the current one, the policy and the history. Returns error codes.</summary>
    public async Task<IReadOnlyList<string>> ChangePasswordAsync(Guid userId, string? currentPassword, string? newPassword, CancellationToken ct)
    {
        if (await FindAsync(userId, ct).ConfigureAwait(false) is not { } account) return [LocalAccountErrors.CurrentPasswordWrong];
        var (user, credential) = account;
        if (hasher.VerifyHashedPassword(LocalAccountKey.Instance, credential.PasswordHash, currentPassword ?? "") == PasswordVerificationResult.Failed)
            return [LocalAccountErrors.CurrentPasswordWrong];

        var recent = await db.PasswordHistory.Where(h => h.UserId == userId).OrderByDescending(h => h.CreatedAt)
            .Take(Math.Max(1, options.PasswordHistory)).Select(h => h.PasswordHash).ToListAsync(ct).ConfigureAwait(false);
        var errors = policy.Validate(user.UserName, newPassword, options.PasswordHistory > 0 ? recent : [credential.PasswordHash], hasher);
        if (errors.Count > 0) return errors;

        await SetPasswordAsync(credential, newPassword!, mustChange: false, ct).ConfigureAwait(false);
        return [];
    }

    /// <summary>An administrator's reset: the user must change it at the next sign-in.</summary>
    public async Task SetTemporaryPasswordAsync(Guid userId, string password, CancellationToken ct)
    {
        if (await db.LocalCredentials.FirstOrDefaultAsync(c => c.UserId == userId, ct).ConfigureAwait(false) is { } credential)
            await SetPasswordAsync(credential, password, mustChange: true, ct).ConfigureAwait(false);
    }

    public async Task UnlockAsync(Guid userId, CancellationToken ct)
    {
        if (await db.LocalCredentials.FirstOrDefaultAsync(c => c.UserId == userId, ct).ConfigureAwait(false) is not { } credential) return;
        credential.LockoutEnd = null;
        credential.AccessFailedCount = 0;
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
    }

    private async Task SetPasswordAsync(LocalCredentialRow credential, string password, bool mustChange, CancellationToken ct)
    {
        var now = time.GetUtcNow();
        credential.PasswordHash = hasher.HashPassword(LocalAccountKey.Instance, password);
        credential.MustChangePassword = mustChange;
        credential.PasswordChangedAt = now;
        credential.LockoutEnd = null;
        credential.AccessFailedCount = 0;
        db.PasswordHistory.Add(new PasswordHistoryRow { UserId = credential.UserId, PasswordHash = credential.PasswordHash, CreatedAt = now });
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
    }

    /// <summary>A random 20-character password with all four character classes (shown once, changed at first sign-in).</summary>
    public static string GeneratePassword()
    {
        const string upper = "ABCDEFGHJKLMNPQRSTUVWXYZ", lower = "abcdefghijkmnopqrstuvwxyz", digits = "23456789", symbols = "!#$%&*+-=?@^_";
        const string all = upper + lower + digits + symbols;
        var chars = new[] { Pick(upper), Pick(lower), Pick(digits), Pick(symbols) }.Concat(Enumerable.Range(0, 16).Select(_ => Pick(all))).ToArray();
        RandomNumberGenerator.Shuffle(chars.AsSpan());
        return new string(chars);

        static char Pick(string set) => set[RandomNumberGenerator.GetInt32(set.Length)];
    }

    [GeneratedRegex(@"^[a-z0-9][a-z0-9._-]{2,63}$")]
    private static partial Regex UserNamePattern();
}

/// <summary>The local password policy may be stricter, never weaker than this floor, in any environment.</summary>
internal sealed class LocalAccountSafetyRule(LocalAccountOptions options) : IStartupSafetyRule
{
    public IEnumerable<string> Check(bool isDevelopment)
    {
        if (!options.Enabled) yield break;
        if (options.MinimumLength < 8) yield return "Identity:Local:MinimumLength must be at least 8.";
        if (options.RequiredCharacterClasses is < 1 or > 4) yield return "Identity:Local:RequiredCharacterClasses must be 1 to 4.";
        if (options.MaxFailedAttempts < 1 || options.LockoutMinutes < 1) yield return "Identity:Local needs MaxFailedAttempts and LockoutMinutes of at least 1.";
        if (!isDevelopment && options.DevAdmin is { Password.Length: > 0 }) yield return "Identity:Local:DevAdmin is Development-only; use the create-admin command.";
    }
}
