using System.Text.Json.Serialization;
using Microsoft.AspNetCore.DataProtection;
using Skeleton.Api;
using Skeleton.BuildingBlocks;
using Skeleton.BuildingBlocks.Persistence;
//#if (UseIauth)
using Skeleton.Integrations.Iauth;
//#endif
//#if (UseAi)
using Skeleton.Modules.Assistant;
//#endif
using Skeleton.Modules.Platform;
using Skeleton.Modules.Platform.Identity;
using Skeleton.Modules.Sample;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddProblemDetails();
builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddOpenApi();
builder.Services.AddHealthChecks();
builder.Services.AddCors(o => o.AddDefaultPolicy(p => p
    .WithOrigins(builder.Configuration.GetSection("Cors:Origins").Get<string[]>() ?? [])
    .AllowAnyHeader().AllowAnyMethod().AllowCredentials()));

// Key ring for Data Protection (TOTP keys of local accounts). Shared folder or a protected store when running more than one instance.
builder.Services.AddDataProtection()
    .SetApplicationName("skeleton")
    .PersistKeysToFileSystem(new DirectoryInfo(builder.Configuration["DataProtection:KeysPath"] is { Length: > 0 } path
        ? path : Path.Combine(builder.Environment.ContentRootPath, "data", "keys")));

//#if (UseIauth)
// Integrations first: they may replace platform defaults (e.g. the e-mail sender).
builder.Services.AddIauthIntegration(builder.Configuration);
//#endif

// The modules of this platform. Add yours here (tools/new-module.ps1 prints the line). Modules:<name>:Enabled=false switches one off.
List<IModule> modules = [new PlatformModule(), new SampleModule()];
//#if (UseAi)
modules.Add(new AssistantModule());
//#endif
var catalog = builder.Services.AddModules(builder.Configuration, builder.Environment, [.. modules]);

var app = builder.Build();
StartupSafety.Enforce(app.Services, app.Environment.IsDevelopment());

if (HostCommands.IsCommand(args))
{
    Environment.ExitCode = await HostCommands.RunAsync(app.Services, args, Console.Out);
    return;
}

if (app.Services.GetRequiredService<DatabaseOptions>() is { } database && (database.MigrateOnStartup || database.IsInMemory))
    await app.Services.GetRequiredService<DatabaseMigrator>().MigrateAsync(CancellationToken.None);
if (app.Environment.IsDevelopment())
{
    await PlatformBootstrap.SeedDevAdminAsync(app.Services, app.Logger, CancellationToken.None);
    app.MapOpenApi().AllowAnonymous();
}

app.UseSecurityHeaders();
app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseCors();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

app.MapGet("/health/live", () => Results.Ok(new { status = "live" })).AllowAnonymous();
// Only the overall status is written, never a check's description.
app.MapHealthChecks("/health/ready", new Microsoft.AspNetCore.Diagnostics.HealthChecks.HealthCheckOptions { Predicate = c => c.Tags.Contains("ready") })
    .AllowAnonymous()
    .WithMetadata(new Microsoft.AspNetCore.Routing.HttpMethodMetadata(["GET", "HEAD"]));
app.MapModules(catalog);

await app.RunAsync();

/// <summary>Entry point marker for WebApplicationFactory in tests.</summary>
public partial class Program;
