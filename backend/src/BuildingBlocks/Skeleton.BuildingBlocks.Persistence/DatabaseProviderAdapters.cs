using Microsoft.EntityFrameworkCore;

namespace Skeleton.BuildingBlocks.Persistence;

/// <summary>
/// Plugs one database engine into EF Core. The engine is chosen per installation by <c>Database:Provider</c>; module code never
/// references a provider. Each module ships one migrations assembly per provider, named <c>{module assembly}.Migrations.{adapter name}</c>.
/// </summary>
public interface IDatabaseProviderAdapter
{
    string Name { get; }

    void Configure(DbContextOptionsBuilder builder, string connectionString, DatabaseUseOptions use);
}

/// <summary>What a module needs from the provider: its schema, its migrations assembly and the command timeout.</summary>
public sealed record DatabaseUseOptions(string Schema, string MigrationsAssembly, int CommandTimeoutSeconds)
{
    public const string HistoryTable = "__migrations";
}

//#if (UseSqlServer)
public sealed class SqlServerProviderAdapter : IDatabaseProviderAdapter
{
    public string Name => DatabaseProviderNames.SqlServer;

    public void Configure(DbContextOptionsBuilder builder, string connectionString, DatabaseUseOptions use)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(use);
        builder.UseSqlServer(connectionString, o => o
            .MigrationsAssembly(use.MigrationsAssembly)
            .MigrationsHistoryTable(DatabaseUseOptions.HistoryTable, use.Schema)
            .CommandTimeout(use.CommandTimeoutSeconds)
            .EnableRetryOnFailure());
    }
}

//#endif
//#if (UsePostgreSql)
public sealed class PostgreSqlProviderAdapter : IDatabaseProviderAdapter
{
    public string Name => DatabaseProviderNames.PostgreSql;

    public void Configure(DbContextOptionsBuilder builder, string connectionString, DatabaseUseOptions use)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(use);
        builder.UseNpgsql(connectionString, o => o
            .MigrationsAssembly(use.MigrationsAssembly)
            .MigrationsHistoryTable(DatabaseUseOptions.HistoryTable, use.Schema)
            .CommandTimeout(use.CommandTimeoutSeconds)
            .EnableRetryOnFailure());
    }
}

//#endif
/// <summary>EF Core in-memory database: no SQL, no migrations, lost on restart. Development and tests only.</summary>
public sealed class InMemoryProviderAdapter : IDatabaseProviderAdapter
{
    public string Name => DatabaseProviderNames.InMemory;

    public void Configure(DbContextOptionsBuilder builder, string connectionString, DatabaseUseOptions use)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.UseInMemoryDatabase(string.IsNullOrWhiteSpace(connectionString) ? "skeleton" : connectionString);
    }
}

/// <summary>The known adapters, looked up by name (case-insensitive).</summary>
public static class DatabaseProviders
{
    private static readonly Dictionary<string, IDatabaseProviderAdapter> Adapters = new(StringComparer.OrdinalIgnoreCase)
    {
//#if (UseSqlServer)
        [DatabaseProviderNames.SqlServer] = new SqlServerProviderAdapter(),
//#endif
//#if (UsePostgreSql)
        [DatabaseProviderNames.PostgreSql] = new PostgreSqlProviderAdapter(),
//#endif
        [DatabaseProviderNames.InMemory] = new InMemoryProviderAdapter()
    };

    public static IReadOnlyCollection<string> Names => [.. Adapters.Values.Select(a => a.Name)];

    public static IDatabaseProviderAdapter Get(string name) =>
        Adapters.TryGetValue(name, out var adapter)
            ? adapter
            : throw new InvalidOperationException($"Database:Provider '{name}' is not supported. Use one of: {string.Join(", ", Names)}.");
}
