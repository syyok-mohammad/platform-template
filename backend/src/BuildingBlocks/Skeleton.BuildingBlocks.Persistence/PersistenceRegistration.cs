using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Skeleton.BuildingBlocks;

namespace Skeleton.BuildingBlocks.Persistence;

/// <summary>A module's database: its schema, <see cref="DbContext"/> type and migrations assembly for the configured provider.</summary>
public sealed record ModuleDatabase(string Module, string Schema, Type ContextType, string Provider, string MigrationsAssembly)
{
    public static string MigrationsAssemblyFor(Type contextType, string provider)
    {
        ArgumentNullException.ThrowIfNull(contextType);
        return $"{contextType.Assembly.GetName().Name}.Migrations.{provider}";
    }
}

public static class PersistenceRegistration
{
    /// <summary>
    /// Registers <typeparamref name="TContext"/> on the provider named in <c>Database:Provider</c>, in schema <paramref name="schema"/>,
    /// adds it to the migrator and adds a <c>db-{module}</c> readiness check.
    /// </summary>
    public static IServiceCollection AddModuleDbContext<TContext>(this IServiceCollection services, IConfiguration configuration, string module, string schema)
        where TContext : DbContext
    {
        var options = services.AddDatabaseOptions(configuration);
        var adapter = DatabaseProviders.Get(options.Provider);
        var database = new ModuleDatabase(module, schema, typeof(TContext), adapter.Name, ModuleDatabase.MigrationsAssemblyFor(typeof(TContext), adapter.Name));
        var use = new DatabaseUseOptions(schema, database.MigrationsAssembly, options.CommandTimeoutSeconds);
        var connectionString = options.ConnectionString ?? string.Empty;
        services.AddDbContext<TContext>(b => adapter.Configure(b, connectionString, use));
        services.AddSingleton(database);
        services.AddHealthChecks().AddCheck<DatabaseHealthCheck<TContext>>($"db-{module}", HealthStatus.Unhealthy, ["ready"]);
        return services;
    }

    /// <summary>Binds <c>Database</c> once (with <c>ConnectionStrings:Default</c> taking precedence) and adds the migrator and the safety rule.</summary>
    public static DatabaseOptions AddDatabaseOptions(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);
        if (services.FirstOrDefault(d => d.ServiceType == typeof(DatabaseOptions))?.ImplementationInstance is DatabaseOptions existing)
            return existing;

        var options = new DatabaseOptions();
        configuration.GetSection(DatabaseOptions.Section).Bind(options);
        if (configuration.GetConnectionString("Default") is { Length: > 0 } fromConnectionStrings)
            options.ConnectionString = fromConnectionStrings;
        services.AddSingleton(options);
        services.TryAddSingleton<DatabaseMigrator>();
        services.AddStartupSafetyRule<DatabaseSafetyRule>();
        return options;
    }
}

/// <summary>Readiness: the module's database answers.</summary>
public sealed class DatabaseHealthCheck<TContext>(IServiceScopeFactory scopes) : IHealthCheck where TContext : DbContext
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TContext>();
        try
        {
            return await db.Database.CanConnectAsync(cancellationToken).ConfigureAwait(false)
                ? HealthCheckResult.Healthy()
                : HealthCheckResult.Unhealthy("Database not reachable.");
        }
#pragma warning disable CA1031 // A health check reports every failure instead of throwing.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            return HealthCheckResult.Unhealthy("Database not reachable.", ex);
        }
    }
}

/// <summary>The in-memory database and a missing connection string are development-only.</summary>
public sealed class DatabaseSafetyRule(DatabaseOptions options) : IStartupSafetyRule
{
    public IEnumerable<string> Check(bool isDevelopment)
    {
        if (isDevelopment) yield break;
        if (options.IsInMemory)
            yield return "Database:Provider is InMemory (data lost on restart). Use SqlServer or PostgreSql outside Development.";
        else if (string.IsNullOrWhiteSpace(options.ConnectionString))
            yield return "Database:ConnectionString (or ConnectionStrings:Default) is missing.";
        if (options.MigrateOnStartup)
            yield return "Database:MigrateOnStartup is Development-only; run 'migrate' from the deployment pipeline.";
    }
}
