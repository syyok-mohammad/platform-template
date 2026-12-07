using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Skeleton.BuildingBlocks.Persistence;
using Skeleton.Modules.Platform.Persistence;

namespace Skeleton.Modules.Platform.Migrations.PostgreSql;

/// <summary>Used by <c>dotnet ef</c> only; no database is contacted to add a migration.</summary>
public sealed class DesignTimeFactory : IDesignTimeDbContextFactory<PlatformDbContext>
{
    public PlatformDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<PlatformDbContext>().UseNpgsql("Host=localhost;Database=design", o => o.MigrationsAssembly(typeof(DesignTimeFactory).Assembly.GetName().Name).MigrationsHistoryTable(DatabaseUseOptions.HistoryTable, PlatformDbContext.Schema)).Options);
}
