using Skeleton.BuildingBlocks.Persistence;
using Skeleton.Modules.Platform.Identity;

namespace Skeleton.Api;

/// <summary>
/// One-shot commands of the API binary, run by the deployment pipeline or an operator:
/// <c>migrate</c> (apply database migrations, then exit) and <c>create-admin --user &lt;name&gt;</c> (break-glass local administrator).
/// </summary>
internal static class HostCommands
{
    public static bool IsCommand(string[] args) => args.Length > 0 && args[0] is "migrate" or "create-admin";

    public static async Task<int> RunAsync(IServiceProvider services, string[] args, TextWriter output)
    {
        switch (args[0])
        {
            case "migrate":
                await services.GetRequiredService<DatabaseMigrator>().MigrateAsync(CancellationToken.None);
                await output.WriteLineAsync("Database is up to date.");
                return 0;
            case "create-admin":
                var index = Array.IndexOf(args, "--user");
                if (index < 0 || index + 1 >= args.Length)
                {
                    await output.WriteLineAsync("Usage: create-admin --user <name>");
                    return 2;
                }

                await services.GetRequiredService<DatabaseMigrator>().MigrateAsync(CancellationToken.None);
                return await PlatformBootstrap.CreateAdminAsync(services, args[index + 1], output, CancellationToken.None);
            default:
                return 2;
        }
    }
}

internal static class SecurityHeaders
{
    /// <summary>Baseline headers for an API that only serves JSON (the portal is served separately and sets its own CSP).</summary>
    public static IApplicationBuilder UseSecurityHeaders(this IApplicationBuilder app) => app.Use(async (context, next) =>
    {
        var headers = context.Response.Headers;
        headers.XContentTypeOptions = "nosniff";
        headers.XFrameOptions = "DENY";
        headers["Referrer-Policy"] = "no-referrer";
        headers.ContentSecurityPolicy = "default-src 'none'; frame-ancestors 'none'";
        await next();
    });
}
