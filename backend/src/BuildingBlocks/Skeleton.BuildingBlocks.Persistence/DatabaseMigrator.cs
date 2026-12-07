using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Skeleton.BuildingBlocks.Persistence;

/// <summary>
/// Brings every module's schema up to date: EF migrations on SQL Server and PostgreSQL, <c>EnsureCreated</c> on the in-memory provider.
/// Run at startup in Development (<c>Database:MigrateOnStartup</c>) and by the <c>migrate</c> command elsewhere.
/// </summary>
public sealed class DatabaseMigrator(IServiceScopeFactory scopes, IEnumerable<ModuleDatabase> databases, DatabaseOptions options, ILogger<DatabaseMigrator> logger)
{
    public async Task MigrateAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        foreach (var database in databases)
        {
            var context = (DbContext)scope.ServiceProvider.GetRequiredService(database.ContextType);
            if (options.IsInMemory)
            {
                await context.Database.EnsureCreatedAsync(cancellationToken).ConfigureAwait(false);
                continue;
            }

            var pending = (await context.Database.GetPendingMigrationsAsync(cancellationToken).ConfigureAwait(false)).ToList();
            if (pending.Count == 0) continue;
            logger.LogInformation("Applying {Count} migration(s) to module {Module} ({Provider}): {Migrations}",
                pending.Count, database.Module, database.Provider, string.Join(", ", pending));
            await context.Database.MigrateAsync(cancellationToken).ConfigureAwait(false);
        }
    }
}
