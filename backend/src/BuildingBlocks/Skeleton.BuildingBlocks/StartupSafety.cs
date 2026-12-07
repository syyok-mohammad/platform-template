using Microsoft.Extensions.DependencyInjection;

namespace Skeleton.BuildingBlocks;

/// <summary>
/// A configuration check run at startup. Any message outside Development stops the host, so unsafe defaults (mock identity, ephemeral
/// keys, plain HTTP, the in-memory database, a cloud LLM endpoint) never reach production. Every module registers its own rules.
/// </summary>
public interface IStartupSafetyRule
{
    IEnumerable<string> Check(bool isDevelopment);
}

public static class StartupSafety
{
    /// <summary>Runs every <see cref="IStartupSafetyRule"/>; throws with all problems if any rule reports one.</summary>
    public static void Enforce(IServiceProvider services, bool isDevelopment)
    {
        var problems = services.GetServices<IStartupSafetyRule>().SelectMany(r => r.Check(isDevelopment)).ToList();
        if (problems.Count > 0)
            throw new InvalidOperationException("Unsafe configuration:\n - " + string.Join("\n - ", problems));
    }

    public static IServiceCollection AddStartupSafetyRule<TRule>(this IServiceCollection services) where TRule : class, IStartupSafetyRule
    {
        services.AddSingleton<IStartupSafetyRule, TRule>();
        return services;
    }
}
