using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http.Resilience;
using Skeleton.BuildingBlocks;

namespace Skeleton.BuildingBlocks.AI;

public static class LlmRegistration
{
    /// <summary>
    /// Registers <see cref="ILlmGateway"/>. An invalid <c>Llm</c> section (unknown provider, missing model, endpoint not on-prem) stops
    /// the host here, at startup, instead of at the first call.
    /// </summary>
    public static IServiceCollection AddLlmGateway(this IServiceCollection services, IConfiguration configuration)
    {
        var section = configuration.GetSection(LlmOptions.Section);
        services.Configure<LlmOptions>(section);
        var options = section.Get<LlmOptions>() ?? new LlmOptions();
        var errors = options.Validate();
        if (errors.Count > 0)
            throw new InvalidOperationException("Invalid Llm configuration:\n- " + string.Join("\n- ", errors));

        var attempt = TimeSpan.FromSeconds(options.AttemptTimeoutSeconds);
        services.AddHttpClient(RoutingChatClientProvider.HttpClientName)
            .ConfigureHttpClient(c => c.Timeout = Timeout.InfiniteTimeSpan)
            .AddStandardResilienceHandler(r =>
            {
                r.AttemptTimeout.Timeout = attempt;
                r.TotalRequestTimeout.Timeout = attempt * (options.MaxRetries + 1) + TimeSpan.FromSeconds(30);
                r.Retry.MaxRetryAttempts = Math.Max(1, options.MaxRetries);
                r.Retry.UseJitter = true;
                r.CircuitBreaker.SamplingDuration = attempt * 2.5;
            });
        services.AddSingleton<IChatClientProvider, RoutingChatClientProvider>();
        services.AddSingleton<ILlmGateway, LlmGateway>();
        services.AddSingleton<IStartupSafetyRule>(new LlmSafetyRule(options));
        services.AddSingleton<IFeatureDescriptor>(new FeatureDescriptor("ai", options.Enabled,
            new Dictionary<string, object?> { ["provider"] = options.Enabled ? LlmProviders.Normalize(options.Provider) : null }));
        return services;
    }
}

/// <summary>The fake model is development-only.</summary>
internal sealed class LlmSafetyRule(LlmOptions options) : IStartupSafetyRule
{
    public IEnumerable<string> Check(bool isDevelopment)
    {
        if (isDevelopment || !options.Enabled) yield break;
        foreach (var profile in options.Profiles.Keys)
            if (options.Resolve(profile).Provider == LlmProviders.Fake)
                yield return $"Llm:Profiles:{profile} uses the Fake provider. Use Local or Vllm outside Development, or set Llm:Enabled=false.";
    }
}
