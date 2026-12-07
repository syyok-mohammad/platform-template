using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Skeleton.Modules.Platform.Identity;

/// <summary>Creating the first administrator: the <c>create-admin</c> command (all environments) and the Development-only DevAdmin seed.</summary>
public static class PlatformBootstrap
{
    /// <summary>Development: creates <c>Identity:Local:DevAdmin</c> when no local account exists yet. The password must change at first sign-in.</summary>
    public static async Task SeedDevAdminAsync(IServiceProvider services, ILogger logger, CancellationToken ct)
    {
        await using var scope = services.CreateAsyncScope();
        var options = scope.ServiceProvider.GetRequiredService<LocalAccountOptions>();
        if (!options.Enabled || options.DevAdmin is not { Password.Length: > 0 } dev) return;
        var local = scope.ServiceProvider.GetRequiredService<LocalAccountService>();
        if (await local.AnyAsync(ct).ConfigureAwait(false)) return;
        var (user, errors) = await local.CreateAsync(new NewLocalUser(dev.UserName, "Administrator", "المسؤول", null, null, [RoleNames.PlatformAdmin]),
            dev.Password, mustChangePassword: true, ct).ConfigureAwait(false);
        if (user is null) logger.LogWarning("DevAdmin not created: {Errors}", string.Join(", ", errors));
        else logger.LogWarning("Development administrator '{User}' created (password from Identity:Local:DevAdmin; change it at first sign-in)", user.UserName);
    }

    /// <summary><c>create-admin --user &lt;name&gt;</c>: creates a local PlatformAdmin with a generated password, printed once.</summary>
    public static async Task<int> CreateAdminAsync(IServiceProvider services, string userName, TextWriter output, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(output);
        await using var scope = services.CreateAsyncScope();
        var local = scope.ServiceProvider.GetRequiredService<LocalAccountService>();
        var password = LocalAccountService.GeneratePassword();
        var (user, errors) = await local.CreateAsync(new NewLocalUser(userName, userName, null, null, null, [RoleNames.PlatformAdmin]), password, true, ct)
            .ConfigureAwait(false);
        if (user is null)
        {
            await output.WriteLineAsync($"Not created: {string.Join(", ", errors)}").ConfigureAwait(false);
            return 1;
        }

        await output.WriteLineAsync($"Administrator '{user.UserName}' created. Temporary password (shown once): {password}").ConfigureAwait(false);
        return 0;
    }
}
