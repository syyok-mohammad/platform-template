using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using IdentityOptions = Skeleton.Modules.Platform.Identity.IdentityOptions;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Skeleton.BuildingBlocks;
using Skeleton.BuildingBlocks.Persistence;
using Skeleton.Modules.Platform.Api;
using Skeleton.Modules.Platform.Audit;
using Skeleton.Modules.Platform.Contracts;
using Skeleton.Modules.Platform.Identity;
using Skeleton.Modules.Platform.Persistence;

namespace Skeleton.Modules.Platform;

/// <summary>
/// Users, roles and permissions, sign-in, tokens, audit and the feature list. Always enabled: every other module relies on it.
/// External identity providers (iauth...) plug in by registering <see cref="IExternalIdentityProvider"/>.
/// </summary>
public sealed class PlatformModule : IModule
{
    public const string AuthRateLimit = "auth";

    public string Name => "platform";

    public IReadOnlyList<string> Permissions => PlatformPermissions.All;

    public bool IsEnabled(IConfiguration configuration) => true;

    public void Register(IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
    {
        services.AddModuleDbContext<PlatformDbContext>(configuration, Name, PlatformDbContext.Schema);
        services.TryAddSingleton(TimeProvider.System);

        var options = new IdentityOptions();
        configuration.GetSection(IdentityOptions.Section).Bind(options);
        services.AddSingleton(options);
        var local = new LocalAccountOptions();
        configuration.GetSection(LocalAccountOptions.Section).Bind(local);
        services.AddSingleton(local);

        services.AddSingleton<RoleCatalog>();
        services.AddSingleton<TokenService>();
        services.AddStartupSafetyRule<TokenSafetyRule>();
        services.AddStartupSafetyRule<LocalAccountSafetyRule>();
        services.AddScoped<RefreshTokenService>();
        services.AddScoped<UserDirectory>();
        services.AddSingleton<LocalPasswordPolicy>();
        services.AddSingleton<IPasswordHasher<LocalAccountKey>, PasswordHasher<LocalAccountKey>>();
        services.AddScoped<LocalAccountService>();
        services.AddScoped<LocalTwoFactorService>();
        services.AddScoped<SignInService>();
        services.AddScoped<UserAdministration>();
        services.AddScoped<AuditReader>();
        services.AddSingleton<IAuditWriter, AuditWriter>();
        services.TryAddSingleton<IEmailSender, LoggingEmailSender>();
        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentUser, HttpCurrentUser>();
        services.AddSingleton<IFeatureDescriptor>(new FeatureDescriptor("localAccounts", local.Enabled, new Dictionary<string, object?>
        {
            ["showOnSignIn"] = local.ShowOnSignIn,
            ["twoFactor"] = local.Enabled && local.TwoFactor.Enabled,
            ["twoFactorRequiredFor"] = local.TwoFactor.RequireForRoles
        }));

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme).Configure<TokenService>((o, tokens) =>
        {
            o.MapInboundClaims = false;
            o.TokenValidationParameters = tokens.ValidationParameters();
            // Browsers cannot send headers on WebSockets: accept ?access_token= on /hubs only.
            o.Events = new JwtBearerEvents
            {
                OnMessageReceived = ctx =>
                {
                    if (ctx.Request.Path.StartsWithSegments("/hubs") && ctx.Request.Query["access_token"] is [{ Length: > 0 } token]) ctx.Token = token;
                    return Task.CompletedTask;
                }
            };
        });
        // Every endpoint needs a signed-in user unless it says AllowAnonymous.
        services.AddAuthorization(o => o.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
        services.AddSingleton<IAuthorizationPolicyProvider, PermissionPolicyProvider>();
        services.AddRateLimiter(o =>
        {
            o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            o.AddPolicy(AuthRateLimit, ctx => RateLimitPartition.GetFixedWindowLimiter(ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                _ => new FixedWindowRateLimiterOptions { PermitLimit = Math.Max(1, options.SignInRateLimitPerMinute), Window = TimeSpan.FromMinutes(1) }));
        });
    }

    public void MapEndpoints(IEndpointRouteBuilder api)
    {
        api.MapAuthEndpoints();
        api.MapPlatformEndpoints();
    }
}

/// <summary>
/// Builds <c>perm:{permission}</c> policies on demand: an authenticated user with that <c>perm</c> claim.
/// </summary>
internal sealed class PermissionPolicyProvider(Microsoft.Extensions.Options.IOptions<AuthorizationOptions> options) : DefaultAuthorizationPolicyProvider(options)
{
    public override async Task<AuthorizationPolicy?> GetPolicyAsync(string policyName)
    {
        if (policyName.StartsWith("perm:", StringComparison.Ordinal))
            return new AuthorizationPolicyBuilder().RequireAuthenticatedUser().RequireClaim(BuildingBlocks.Permissions.ClaimType, policyName[5..]).Build();
        return await base.GetPolicyAsync(policyName).ConfigureAwait(false);
    }
}
