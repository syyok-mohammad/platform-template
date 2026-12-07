using System.Globalization;
using System.Security.Claims;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Skeleton.BuildingBlocks;
using Skeleton.Modules.Platform.Identity;

namespace Skeleton.Modules.Platform.Api;

public sealed record LoginRequest(string? UserName, string? Password, string? Provider = null);
public sealed record VerifyCodeRequest(string? StepToken, string? Code);
public sealed record ResendCodeRequest(string? StepToken);
public sealed record SsoRequest(string? Provider, string? Code);
public sealed record ChangePasswordRequest(string? StepToken, string? CurrentPassword, string? NewPassword);
public sealed record ProviderDto(string Name, string DisplayName, string DisplayNameAr, bool Sso, string? SsoBaseUrl, string? SsoClientId, bool External = true);

public sealed record SignInResponse(
    string Status,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? StepToken,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? AccessToken,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] DateTimeOffset? AccessTokenExpiresAt,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] MeDto? User,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? BrowserBindCode,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? CodeDestination,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? AuthenticatorUri,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? AuthenticatorKey,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<string>? RecoveryCodes);

/// <summary><c>/api/v1/auth/*</c> (anonymous, rate-limited) and <c>/api/v1/me</c>.</summary>
public static class AuthEndpoints
{
    public const string RefreshCookie = "__Host-skeleton-rt";

    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder api)
    {
        var auth = api.MapGroup("/auth").WithTags("auth").AllowAnonymous().RequireRateLimiting(PlatformModule.AuthRateLimit);
        auth.MapGet("/providers", (SignInService signIn, IdentityOptions options, LocalPasswordPolicy policy) =>
        {
            var providers = signIn.Providers.Select(p => new ProviderDto(p.Name, p.DisplayName, p.DisplayNameAr, p.SupportsSso && p.BrowserSso is not null,
                p.BrowserSso?.BaseUrl, p.BrowserSso?.ClientId)).ToList();
            if (signIn.Local is { Enabled: true, ShowOnSignIn: true } local)
                providers.Add(new ProviderDto(LocalAccountOptions.ProviderName, local.DisplayName, local.DisplayNameAr, false, null, null, External: false));
            var defaultProvider = providers.Any(p => p.Name == options.DefaultProvider) ? options.DefaultProvider : providers.FirstOrDefault()?.Name;
            return Results.Ok(new { defaultProvider, providers, passwordPolicy = policy.Describe() });
        });
        auth.MapPost("/login", async (LoginRequest body, SignInService signIn, HttpContext http) =>
            Respond(http, await signIn.PasswordAsync(body.Provider, body.UserName, body.Password, http.RequestAborted)));
        auth.MapPost("/password", async (ChangePasswordRequest body, SignInService signIn, HttpContext http) =>
            Respond(http, await signIn.ChangePasswordAsync(body.StepToken, body.CurrentPassword, body.NewPassword, http.RequestAborted)));
        auth.MapPost("/otp/verify", async (VerifyCodeRequest body, SignInService signIn, HttpContext http) =>
            Respond(http, await signIn.VerifyCodeAsync(body.StepToken, body.Code, http.RequestAborted)));
        auth.MapPost("/otp/resend", async (ResendCodeRequest body, SignInService signIn, HttpContext http) =>
            Respond(http, await signIn.ResendCodeAsync(body.StepToken, http.RequestAborted)));
        auth.MapPost("/sso", async (SsoRequest body, SignInService signIn, HttpContext http) =>
            Respond(http, await signIn.SsoAsync(body.Provider, body.Code, http.RequestAborted)));
        auth.MapPost("/refresh", async (SignInService signIn, HttpContext http) =>
            Respond(http, await signIn.RefreshAsync(http.Request.Cookies[RefreshCookie], http.RequestAborted)));
        auth.MapPost("/logout", async (SignInService signIn, HttpContext http) =>
        {
            await signIn.LogoutAsync(http.Request.Cookies[RefreshCookie], http.RequestAborted);
            http.Response.Cookies.Delete(RefreshCookie, Cookie(null));
            return Results.NoContent();
        });

        var me = api.MapGroup("/me").WithTags("me").RequireAuthorization(); // any signed-in user; explicit, not only the fallback policy
        me.MapGet("/", async (ClaimsPrincipal principal, SignInService signIn, CancellationToken ct) =>
            UserId(principal) is { } id && await signIn.MeAsync(id, [.. principal.FindAll("amr").Select(c => c.Value)], ct) is { } dto
                ? Results.Ok(dto)
                : ApiProblem.Of(AuthErrors.SessionExpired, StatusCodes.Status401Unauthorized));
        me.MapPost("/password", async (ChangeOwnPasswordRequest body, ClaimsPrincipal principal, UserAdministration admin, RefreshTokenService refresh, HttpContext http) =>
        {
            if (UserId(principal) is not { } id) return ApiProblem.Of(AuthErrors.SessionExpired, StatusCodes.Status401Unauthorized);
            var result = await admin.ChangeOwnPasswordAsync(id, body, http.RequestAborted);
            if (result.Outcome != AdminOutcome.Ok) return PlatformEndpoints.AdminResponse(result);
            var (token, expires) = await refresh.IssueAsync(id, [.. principal.FindAll("amr").Select(c => c.Value)], http.RequestAborted);
            http.Response.Cookies.Append(RefreshCookie, token, Cookie(expires));
            return Results.NoContent();
        });
        me.MapPost("/two-factor/setup", async (ClaimsPrincipal principal, UserAdministration admin, CancellationToken ct) =>
            UserId(principal) is { } id ? PlatformEndpoints.AdminResponse(await admin.StartOwnTwoFactorAsync(id, ct)) : ApiProblem.Of(AuthErrors.SessionExpired, 401));
        me.MapPost("/two-factor/confirm", async (ConfirmTwoFactorRequest body, ClaimsPrincipal principal, UserAdministration admin, CancellationToken ct) =>
            UserId(principal) is { } id ? PlatformEndpoints.AdminResponse(await admin.ConfirmOwnTwoFactorAsync(id, body, ct)) : ApiProblem.Of(AuthErrors.SessionExpired, 401));
        return api;
    }

    internal static Guid? UserId(ClaimsPrincipal principal) => Guid.TryParse(principal.FindFirstValue("sub"), out var id) ? id : null;

    private static IResult Respond(HttpContext http, SignInOutcome result)
    {
        if (result.IsError)
        {
            if (result.ErrorCode == AuthErrors.SessionExpired) http.Response.Cookies.Delete(RefreshCookie, Cookie(null));
            if (result.RetryAt is { } retryAt)
                http.Response.Headers.RetryAfter = Math.Max(1, (int)Math.Ceiling((retryAt - DateTimeOffset.UtcNow).TotalSeconds)).ToString(CultureInfo.InvariantCulture);
            return ApiProblem.Of(result.ErrorCode!, result.ErrorStatus, errors: result.Errors?.ToDictionary(kv => kv.Key, kv => kv.Value));
        }

        if (result.RefreshToken is not null) http.Response.Cookies.Append(RefreshCookie, result.RefreshToken, Cookie(result.RefreshTokenExpiresAt));
        return Results.Ok(new SignInResponse(result.Status, result.StepToken, result.AccessToken, result.AccessTokenExpiresAt, result.User,
            result.BrowserBindCode, result.CodeDestination, result.AuthenticatorUri, result.AuthenticatorKey, result.RecoveryCodes));
    }

    /// <summary><c>__Host-</c>: Secure, Path=/, no Domain. HttpOnly + SameSite=Strict keep it from scripts and other sites.</summary>
    private static CookieOptions Cookie(DateTimeOffset? expires) => new()
    {
        HttpOnly = true, Secure = true, SameSite = SameSiteMode.Strict, Path = "/", Expires = expires, IsEssential = true
    };
}
