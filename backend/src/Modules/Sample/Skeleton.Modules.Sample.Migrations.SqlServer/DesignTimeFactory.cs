using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Skeleton.BuildingBlocks.Persistence;
using Skeleton.Modules.Sample;

namespace Skeleton.Modules.Sample.Migrations.SqlServer;

/// <summary>Used by <c>dotnet ef</c> only; no database is contacted to add a migration.</summary>
public sealed class DesignTimeFactory : IDesignTimeDbContextFactory<SampleDbContext>
{
    public SampleDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<SampleDbContext>().UseSqlServer("Server=.;Database=design;Trusted_Connection=True;TrustServerCertificate=True", o => o.MigrationsAssembly(typeof(DesignTimeFactory).Assembly.GetName().Name).MigrationsHistoryTable(DatabaseUseOptions.HistoryTable, SampleDbContext.Schema)).Options);
}
