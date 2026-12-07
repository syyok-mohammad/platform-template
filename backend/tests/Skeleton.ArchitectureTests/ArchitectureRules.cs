using System.Reflection;
using NetArchTest.Rules;

namespace Skeleton.ArchitectureTests;

/// <summary>
/// The rules of docs/session-context/ARCHITECTURE_RULES.md that a test can check. A failing rule means the design was broken,
/// not that the test is wrong: fix the code, or change the rule through an ADR.
/// </summary>
public sealed class ArchitectureRules
{
    private static readonly string[] ModuleNames = DiscoverModules();

    private static Assembly Load(string name) => Assembly.Load(name);

    private static string[] DiscoverModules() =>
        [.. AppDomain.CurrentDomain.GetAssemblies().Concat(LoadAll()).Select(a => a.GetName().Name!)
            .Where(n => n.StartsWith("Skeleton.Modules.", StringComparison.Ordinal) && !n.Contains(".Migrations.", StringComparison.Ordinal)
                && !n.EndsWith(".Contracts", StringComparison.Ordinal))
            .Select(n => n["Skeleton.Modules.".Length..]).Distinct()];

    private static IEnumerable<Assembly> LoadAll() =>
        Directory.GetFiles(AppContext.BaseDirectory, "Skeleton.*.dll").Select(f => Assembly.LoadFrom(f));

    [Fact]
    public void Modules_use_each_other_only_through_contracts()
    {
        foreach (var module in ModuleNames)
        {
            var others = ModuleNames.Where(m => m != module).Select(m => $"Skeleton.Modules.{m}").ToArray();
            var result = Types.InAssembly(Load($"Skeleton.Modules.{module}"))
                .ShouldNot().HaveDependencyOnAny([.. others.SelectMany(o => new[] { o, o + ".Persistence", o + ".Identity", o + ".Api" })])
                .GetResult();
            Assert.True(result.IsSuccessful, $"{module} depends on another module's internals: {string.Join(", ", result.FailingTypeNames ?? [])}");
        }
    }

    [Fact]
    public void Contracts_depend_on_nothing_but_the_framework()
    {
        foreach (var contracts in LoadAll().Where(a => a.GetName().Name!.EndsWith(".Contracts", StringComparison.Ordinal)))
        {
            var result = Types.InAssembly(contracts).ShouldNot()
                .HaveDependencyOnAny("Microsoft.EntityFrameworkCore", "Microsoft.AspNetCore", "Skeleton.BuildingBlocks.Persistence").GetResult();
            Assert.True(result.IsSuccessful, $"{contracts.GetName().Name} must stay plain: {string.Join(", ", result.FailingTypeNames ?? [])}");
        }
    }

    /// <summary>The model never reaches the database: AI code has no EF Core, ADO.NET or persistence dependency (ADR 0006).</summary>
    [Fact]
    public void Ai_code_cannot_touch_the_database()
    {
        foreach (var name in new[] { "Skeleton.BuildingBlocks.AI", "Skeleton.Modules.Assistant" })
        {
            var assembly = LoadAll().FirstOrDefault(a => a.GetName().Name == name);
            if (assembly is null) continue; // AI not included in this project
            var result = Types.InAssembly(assembly).ShouldNot()
                .HaveDependencyOnAny("Microsoft.EntityFrameworkCore", "Microsoft.Data.SqlClient", "Npgsql", "System.Data", "Skeleton.BuildingBlocks.Persistence",
                    "System.IO.File", "System.Diagnostics.Process")
                .GetResult();
            Assert.True(result.IsSuccessful, $"{name} must not access data stores, files or processes: {string.Join(", ", result.FailingTypeNames ?? [])}");
        }
    }

    [Fact]
    public void Building_blocks_do_not_depend_on_modules()
    {
        foreach (var assembly in LoadAll().Where(a => a.GetName().Name!.StartsWith("Skeleton.BuildingBlocks", StringComparison.Ordinal)))
        {
            var result = Types.InAssembly(assembly).ShouldNot().HaveDependencyOn("Skeleton.Modules").GetResult();
            Assert.True(result.IsSuccessful, $"{assembly.GetName().Name} depends on a module.");
        }
    }
}
