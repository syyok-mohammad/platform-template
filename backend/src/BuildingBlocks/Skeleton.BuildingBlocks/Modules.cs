using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Skeleton.BuildingBlocks;

/// <summary>
/// One business module of the modular monolith (ADR 0003). A module owns its services, endpoints, permissions and database schema.
/// Other modules may use only its <c>*.Contracts</c> project; the architecture tests enforce that.
/// </summary>
public interface IModule
{
    /// <summary>Stable key: route prefix (<c>/api/v1/{name}</c>), schema name and feature name. Lower case.</summary>
    string Name { get; }

    /// <summary>Permissions this module checks. They appear in the role catalog and the portal.</summary>
    IReadOnlyList<string> Permissions { get; }

    /// <summary>False keeps the module out of the host (its services, endpoints and migrations). Read from <c>Modules:{Name}:Enabled</c>.</summary>
    bool IsEnabled(IConfiguration configuration) => configuration.GetValue($"Modules:{Name}:Enabled", true);

    void Register(IServiceCollection services, IConfiguration configuration, IHostEnvironment environment);

    void MapEndpoints(IEndpointRouteBuilder api);
}

/// <summary>The modules the host runs, in registration order.</summary>
public sealed class ModuleCatalog(IReadOnlyList<IModule> modules)
{
    public IReadOnlyList<IModule> Modules { get; } = modules;

    public IReadOnlyList<string> AllPermissions => [.. Modules.SelectMany(m => m.Permissions).Distinct().Order(StringComparer.Ordinal)];
}

public static class ModuleHostExtensions
{
    /// <summary>Registers every enabled module and the <see cref="ModuleCatalog"/>.</summary>
    public static ModuleCatalog AddModules(this IServiceCollection services, IConfiguration configuration, IHostEnvironment environment,
        params IModule[] modules)
    {
        ArgumentNullException.ThrowIfNull(modules);
        var enabled = modules.Where(m => m.IsEnabled(configuration)).ToList();
        var catalog = new ModuleCatalog(enabled);
        services.AddSingleton(catalog);
        foreach (var module in enabled) module.Register(services, configuration, environment);
        return catalog;
    }

    /// <summary>Maps each module under <c>/api/v{ApiVersions.Current}</c>. Modules choose their own sub-routes (usually <c>/{name}</c>).</summary>
    public static IEndpointRouteBuilder MapModules(this IEndpointRouteBuilder app, ModuleCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        var api = app.MapGroup(ApiVersions.Prefix(ApiVersions.Current));
        foreach (var module in catalog.Modules) module.MapEndpoints(api);
        return app;
    }
}
