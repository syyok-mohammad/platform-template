using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using SASO.InternalAuth.Client;
using Skeleton.BuildingBlocks;
using Skeleton.Modules.Platform.Contracts;

namespace Skeleton.Integrations.Iauth;

public static class IauthRegistration
{
    /// <summary>
    /// Adds iauth as a sign-in provider when <c>Identity:Iauth:Enabled</c> is true, plus the optional directory and e-mail features.
    /// Call before the Platform module registers its defaults, so the iauth e-mail sender wins.
    /// </summary>
    public static IServiceCollection AddIauthIntegration(this IServiceCollection services, IConfiguration configuration)
    {
        var options = new IauthOptions();
        configuration.GetSection(IauthOptions.Section).Bind(options);
        services.AddSingleton<IFeatureDescriptor>(new FeatureDescriptor("iauth", options.Enabled, new Dictionary<string, object?>
        {
            ["otp"] = options.Otp.ToString(),
            ["sso"] = options.Enabled && options.Features.Sso,
            ["directory"] = options.Enabled && options.Features.Directory,
            ["notifications"] = options.Enabled && options.Features.Notifications
        }));
        if (!options.Enabled) return services;

        services.AddSingleton(options);
        services.AddInternalAuthClient(configuration);
        // The in-process mock follows the application's OTP choice.
        services.PostConfigure<InternalAuthClientOptions>(o =>
        {
            if (options.Otp != IauthOtpMode.Server) o.MockRequireOtp = options.Otp == IauthOtpMode.Required;
        });
        services.AddScoped<IExternalIdentityProvider, IauthIdentityProvider>();
        services.AddSingleton<IStartupSafetyRule, IauthSafetyRule>();
        if (options.Features.Directory) services.AddScoped<IPeopleDirectory, IauthPeopleDirectory>();
        if (options.Features.Notifications) services.Replace(ServiceDescriptor.Singleton<IEmailSender, IauthEmailSender>());
        return services;
    }
}

/// <summary>The in-process mock (any password, fixed OTP) and plain-HTTP iauth are development-only.</summary>
internal sealed class IauthSafetyRule(IOptions<InternalAuthClientOptions> clientOptions, IauthOptions adapter) : IStartupSafetyRule
{
    public IEnumerable<string> Check(bool isDevelopment)
    {
        if (isDevelopment) yield break;
        var o = clientOptions.Value;
        if (o.Mode == InternalAuthClientMode.Mock)
        {
            yield return "InternalAuthClient:Mode is Mock (any password, fixed OTP). Use Remote outside Development.";
            yield break;
        }

        if (!o.BaseUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            yield return "InternalAuthClient:BaseUrl must use https outside Development.";
        if (adapter.Features.Sso && !IauthIdentityProvider.BrowserEndpoint(o, adapter).BaseUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            yield return "Identity:Iauth:BrowserBaseUrl must be an absolute https URL outside Development.";
        if (string.IsNullOrWhiteSpace(o.ResolveSecret()))
            yield return $"The iauth client secret is missing (environment variable {o.ClientSecretEnvironmentVariable}).";
    }
}
