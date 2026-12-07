using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Skeleton.BuildingBlocks;
using Skeleton.Modules.Platform.Contracts;

namespace Skeleton.Modules.Platform.Identity;

/// <summary>Platform JWTs: access tokens (15 min, kept in memory by the portal) and step tokens (pending sign-in, 10 min).</summary>
public sealed class TokenService
{
    private const string StepAudienceSuffix = ":step";
    private readonly TokenOptions _options;
    private readonly TimeProvider _time;
    private readonly RoleCatalog _roles;
    private readonly SymmetricSecurityKey _key;
    private readonly JsonWebTokenHandler _handler = new() { SetDefaultTimesOnTokenCreation = false };

    public TokenService(IdentityOptions options, RoleCatalog roles, TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(options);
        _options = options.Tokens;
        _roles = roles;
        _time = time;
        IsEphemeral = string.IsNullOrWhiteSpace(_options.SigningKey);
        _key = new SymmetricSecurityKey(IsEphemeral ? RandomNumberGenerator.GetBytes(64) : Convert.FromBase64String(_options.SigningKey!));
    }

    public bool IsEphemeral { get; }

    public (string Token, DateTimeOffset ExpiresAt) IssueAccessToken(PlatformUser user, IReadOnlyList<string> amr)
    {
        ArgumentNullException.ThrowIfNull(user);
        var now = _time.GetUtcNow();
        var expires = now.AddMinutes(_options.AccessTokenMinutes);
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new("preferred_username", user.UserName),
            new("name", user.DisplayName),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString("N"))
        };
        claims.AddRange(user.Roles.Select(r => new Claim("role", r)));
        claims.AddRange(_roles.PermissionsOf(user.Roles).Select(p => new Claim(Permissions.ClaimType, p)));
        claims.AddRange(amr.Select(a => new Claim("amr", a)));
        return (Create(claims, _options.Audience, now, expires), expires);
    }

    public string IssueStepToken(ExternalPendingSignIn pending) => IssueStep("pending", JsonSerializer.Serialize(pending, JsonDefaults.Options));

    public async Task<ExternalPendingSignIn?> ReadStepTokenAsync(string? token) =>
        await ReadStepAsync(token, "pending").ConfigureAwait(false) is { } json ? JsonSerializer.Deserialize<ExternalPendingSignIn>(json, JsonDefaults.Options) : null;

    /// <summary>A step of a local-account sign-in (password change, second factor). Never accepted as an access token.</summary>
    public string IssueLocalStepToken(LocalSignInStep step) => IssueStep("local", JsonSerializer.Serialize(step, JsonDefaults.Options));

    public async Task<LocalSignInStep?> ReadLocalStepTokenAsync(string? token) =>
        await ReadStepAsync(token, "local").ConfigureAwait(false) is { } json ? JsonSerializer.Deserialize<LocalSignInStep>(json, JsonDefaults.Options) : null;

    /// <summary>Access-token validation. Step tokens use another audience, so they can never be used as access tokens.</summary>
    public TokenValidationParameters ValidationParameters() => Parameters(_options.Audience);

    private string IssueStep(string claim, string json)
    {
        var now = _time.GetUtcNow();
        return Create([new Claim(claim, json)], _options.Audience + StepAudienceSuffix, now, now.AddMinutes(_options.StepTokenMinutes));
    }

    private async Task<string?> ReadStepAsync(string? token, string claim)
    {
        if (string.IsNullOrWhiteSpace(token)) return null;
        var result = await _handler.ValidateTokenAsync(token, Parameters(_options.Audience + StepAudienceSuffix)).ConfigureAwait(false);
        return result.IsValid && result.Claims.TryGetValue(claim, out var json) && json is string s ? s : null;
    }

    private TokenValidationParameters Parameters(string audience) => new()
    {
        ValidIssuer = _options.Issuer,
        ValidAudience = audience,
        IssuerSigningKey = _key,
        ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
        ClockSkew = TimeSpan.FromSeconds(30),
        NameClaimType = "name",
        RoleClaimType = "role",
        LifetimeValidator = (notBefore, expires, _, _) =>
            expires is { } e && e > _time.GetUtcNow().UtcDateTime.AddSeconds(-30) && (notBefore is null || notBefore <= _time.GetUtcNow().UtcDateTime.AddSeconds(30))
    };

    private string Create(IEnumerable<Claim> claims, string audience, DateTimeOffset now, DateTimeOffset expires) =>
        _handler.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = _options.Issuer,
            Audience = audience,
            Subject = new ClaimsIdentity(claims),
            IssuedAt = now.UtcDateTime,
            NotBefore = now.UtcDateTime,
            Expires = expires.UtcDateTime,
            SigningCredentials = new SigningCredentials(_key, SecurityAlgorithms.HmacSha256)
        });
}

/// <summary>A pending local sign-in step. <see cref="Stamp"/> is the password-change time, so the token dies when the password changes.</summary>
public sealed record LocalSignInStep(Guid UserId, string Step, IReadOnlyList<string> Amr, long Stamp);

/// <summary>An ephemeral signing key logs everyone out on restart and differs between instances: development only.</summary>
internal sealed class TokenSafetyRule(TokenService tokens) : IStartupSafetyRule
{
    public IEnumerable<string> Check(bool isDevelopment)
    {
        if (!isDevelopment && tokens.IsEphemeral)
            yield return "Identity:Tokens:SigningKey is not set (a random per-process key is development-only).";
    }
}

/// <summary>
/// Opaque refresh tokens in an HttpOnly cookie, stored hashed, rotated on every use. Presenting an already-rotated token revokes every
/// session of that user (token theft detection).
/// </summary>
public sealed class RefreshTokenService(IdentityOptions options, Persistence.PlatformDbContext db, TimeProvider time)
{
    public async Task<(string Token, DateTimeOffset ExpiresAt)> IssueAsync(Guid userId, IReadOnlyList<string> amr, CancellationToken ct)
    {
        var token = Base64UrlEncoder.Encode(RandomNumberGenerator.GetBytes(32));
        var expires = time.GetUtcNow().AddHours(options.Tokens.RefreshTokenHours);
        db.RefreshTokens.Add(new Persistence.RefreshTokenRow { TokenHash = Hash(token), UserId = userId, Amr = string.Join(',', amr), ExpiresAt = expires });
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return (token, expires);
    }

    public async Task<(Guid UserId, IReadOnlyList<string> Amr, string Token, DateTimeOffset ExpiresAt)?> RotateAsync(string? token, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(token)) return null;
        var row = await db.RefreshTokens.FindAsync([Hash(token)], ct).ConfigureAwait(false);
        if (row is null) return null;
        if (row.Used)
        {
            await RevokeAllAsync(row.UserId, ct).ConfigureAwait(false);
            return null;
        }

        row.Used = true;
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        if (row.ExpiresAt <= time.GetUtcNow()) return null;
        IReadOnlyList<string> amr = row.Amr.Split(',', StringSplitOptions.RemoveEmptyEntries);
        var (next, expires) = await IssueAsync(row.UserId, amr, ct).ConfigureAwait(false);
        return (row.UserId, amr, next, expires);
    }

    public async Task RevokeAsync(string? token, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(token)) return;
        if (await db.RefreshTokens.FindAsync([Hash(token)], ct).ConfigureAwait(false) is { } row)
        {
            db.RefreshTokens.Remove(row);
            await db.SaveChangesAsync(ct).ConfigureAwait(false);
        }
    }

    public async Task RevokeAllAsync(Guid userId, CancellationToken ct)
    {
        db.RefreshTokens.RemoveRange(db.RefreshTokens.Where(r => r.UserId == userId));
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
    }

    internal static string Hash(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}
