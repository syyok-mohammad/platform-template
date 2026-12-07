namespace Skeleton.BuildingBlocks.Persistence;

/// <summary>
/// Configuration section <c>Database</c>. One database per installation; each module owns a schema in it (ADR 0004).
/// <code>
/// "Database": { "Provider": "SqlServer",  "ConnectionString": "Server=...;Database=skeleton;..." }
/// "Database": { "Provider": "PostgreSql", "ConnectionString": "Host=...;Database=skeleton;..." }
/// "Database": { "Provider": "InMemory" }   // Development and tests only
/// </code>
/// The connection string can also come from <c>ConnectionStrings:Default</c> (user secrets, environment variable
/// <c>ConnectionStrings__Default</c>), which wins. Never commit one with a password.
/// </summary>
public sealed class DatabaseOptions
{
    public const string Section = "Database";

    public string Provider { get; set; } = DatabaseProviderNames.InMemory;

    public string? ConnectionString { get; set; }

    public int CommandTimeoutSeconds { get; set; } = 30;

    /// <summary>Apply pending migrations at startup. Development only; elsewhere run <c>dotnet Skeleton.Api.dll migrate</c> from the pipeline.</summary>
    public bool MigrateOnStartup { get; set; }

    public bool IsInMemory => string.Equals(Provider, DatabaseProviderNames.InMemory, StringComparison.OrdinalIgnoreCase);
}

public static class DatabaseProviderNames
{
    public const string SqlServer = "SqlServer";
    public const string PostgreSql = "PostgreSql";
    public const string InMemory = "InMemory";
}
