using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Skeleton.BuildingBlocks.Persistence;
using Skeleton.Modules.Sample;

namespace Skeleton.Modules.Sample.Migrations.PostgreSql;

/// <summary>Used by <c>dotnet ef</c> only; no database is contacted to add a migration.</summary>
public sealed class DesignTimeFactory : IDesignTimeDbContextFactory<SampleDbContext>
{
    public SampleDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<SampleDbContext>().UseNpgsql("Host=localhost;Database=design", o => o.MigrationsAssembly(typeof(DesignTimeFactory).Assembly.GetName().Name).MigrationsHistoryTable(DatabaseUseOptions.HistoryTable, SampleDbContext.Schema)).Options);
}
