using Skeleton.BuildingBlocks;

namespace Skeleton.Modules.Platform.Identity;

/// <summary>Configuration section <c>Identity</c>.</summary>
public sealed class IdentityOptions
{
    public const string Section = "Identity";

    /// <summary>Provider used when the sign-in request names none: <c>local</c> or an external provider such as <c>iauth</c>.</summary>
    public string DefaultProvider { get; set; } = LocalAccountOptions.ProviderName;

    /// <summary>Sign-in calls (<c>/auth/*</c>) allowed per client IP per minute; the rest get 429.</summary>
    public int SignInRateLimitPerMinute { get; set; } = 30;

    public TokenOptions Tokens { get; set; } = new();

    /// <summary>Roles given to a user on first sign-in through an external provider (just-in-time provisioning).</summary>
    public List<string> DefaultRoles { get; set; } = [RoleNames.Member];

    /// <summary>Bootstrap roles by user name, applied when the user is first provisioned (e.g. the first administrator from iauth).</summary>
    public Dictionary<string, List<string>> SeedRoles { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Role → permissions. <c>*</c> grants every permission. Replaces the defaults when set, so roles are reshaped in configuration,
    /// never in code (endpoints check permissions only).
    /// </summary>
    public Dictionary<string, List<string>> Roles { get; set; } = new(StringComparer.Ordinal);
}

public sealed class TokenOptions
{
    public string Issuer { get; set; } = "skeleton";
    public string Audience { get; set; } = "skeleton-api";
    public int AccessTokenMinutes { get; set; } = 15;
    public int RefreshTokenHours { get; set; } = 8;
    public int StepTokenMinutes { get; set; } = 10;

    /// <summary>
    /// Base64 HMAC key (≥ 32 bytes) from the vault or environment (<c>Identity__Tokens__SigningKey</c>). Empty = a random key per process:
    /// development only.
    /// </summary>
    public string? SigningKey { get; set; }
}

/// <summary>
/// <c>Identity:Local</c>: accounts the platform keeps itself (break-glass administrator, people without a directory account).
/// Defaults follow DMP ADR 0026.
/// </summary>
public sealed class LocalAccountOptions
{
    public const string Section = "Identity:Local";
    public const string ProviderName = "local";

    /// <summary>Accept local sign-ins at all.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>Offer local accounts on the sign-in page. When false the break-glass admin can still sign in with <c>provider=local</c>.</summary>
    public bool ShowOnSignIn { get; set; } = true;

    public string DisplayName { get; set; } = "Local account";
    public string DisplayNameAr { get; set; } = "حساب محلي";

    public int MinimumLength { get; set; } = 12;

    /// <summary>How many of the four classes (upper, lower, digit, symbol) a password must contain.</summary>
    public int RequiredCharacterClasses { get; set; } = 3;

    /// <summary>The last N passwords cannot be reused (0 = off).</summary>
    public int PasswordHistory { get; set; } = 5;

    public int MaxFailedAttempts { get; set; } = 5;

    public int LockoutMinutes { get; set; } = 15;

    /// <summary>0 = never expire.</summary>
    public int PasswordExpiryDays { get; set; }

    public LocalTwoFactorOptions TwoFactor { get; set; } = new();

    /// <summary>Development only: creates this administrator at startup when no local account exists (password must change at first sign-in).</summary>
    public DevAdminOptions? DevAdmin { get; set; }
}

/// <summary><c>Identity:Local:TwoFactor</c>: authenticator-app (TOTP) second factor for local accounts.</summary>
public sealed class LocalTwoFactorOptions
{
    /// <summary>False: no second factor for local accounts at all (enrolment endpoints refuse; sign-in skips the step).</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>Users with any of these roles must use an authenticator app; they enrol at their next sign-in.</summary>
    public List<string> RequireForRoles { get; set; } = [RoleNames.PlatformAdmin];

    /// <summary>Name the authenticator app shows next to the code.</summary>
    public string Issuer { get; set; } = "Skeleton";
}

public sealed class DevAdminOptions
{
    public string UserName { get; set; } = "admin";
    public string Password { get; set; } = "";
}

public static class RoleNames
{
    public const string PlatformAdmin = "PlatformAdmin";
    public const string Member = "Member";
    public const string Auditor = "Auditor";
}

/// <summary>Role → permission grants, from <c>Identity:Roles</c> or the defaults below. <c>*</c> expands to every module permission.</summary>
public sealed class RoleCatalog
{
    private readonly IReadOnlyDictionary<string, IReadOnlyList<string>> _grants;

    public RoleCatalog(IdentityOptions options, ModuleCatalog modules)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(modules);
        var all = modules.AllPermissions;
        var source = options.Roles.Count > 0
            ? options.Roles.ToDictionary(kv => kv.Key, kv => (IReadOnlyList<string>)kv.Value, StringComparer.Ordinal)
            : Defaults(all);
        _grants = source.ToDictionary(kv => kv.Key,
            kv => (IReadOnlyList<string>)[.. (kv.Value.Contains(Permissions.All) ? all : kv.Value).Distinct().Order(StringComparer.Ordinal)],
            StringComparer.Ordinal);
    }

    public IReadOnlyDictionary<string, IReadOnlyList<string>> Grants => _grants;

    public bool Exists(string role) => _grants.ContainsKey(role);

    public IReadOnlyList<string> PermissionsOf(IEnumerable<string> roles) =>
        [.. roles.SelectMany(r => _grants.TryGetValue(r, out var p) ? p : []).Distinct().Order(StringComparer.Ordinal)];

    private static Dictionary<string, IReadOnlyList<string>> Defaults(IReadOnlyList<string> all) => new(StringComparer.Ordinal)
    {
        [RoleNames.PlatformAdmin] = [Permissions.All],
        [RoleNames.Auditor] = [PlatformPermissions.AuditRead],
        [RoleNames.Member] = [.. all.Where(p => !p.StartsWith("platform.", StringComparison.Ordinal))]
    };
}

public static class PlatformPermissions
{
    public const string UsersManage = "platform.users.manage";
    public const string AuditRead = "platform.audit.read";

    public static readonly IReadOnlyList<string> All = [UsersManage, AuditRead];
}
