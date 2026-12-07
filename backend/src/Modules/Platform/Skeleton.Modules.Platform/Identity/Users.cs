using Microsoft.EntityFrameworkCore;
using Skeleton.BuildingBlocks;
using Skeleton.BuildingBlocks.Persistence;
using Skeleton.Modules.Platform.Contracts;
using Skeleton.Modules.Platform.Persistence;

namespace Skeleton.Modules.Platform.Identity;

/// <summary>The platform's own view of a person. Roles live here, never in the identity provider.</summary>
public sealed record PlatformUser(
    Guid Id, string Provider, string Subject, string UserName, string? Email, string DisplayName, string? DisplayNameAr, string? Department,
    IReadOnlyList<string> Roles, bool IsActive, DateTimeOffset CreatedAt, DateTimeOffset? LastSignInAt)
{
    internal static PlatformUser From(UserRow row) => new(row.Id, row.Provider, row.Subject, row.UserName, row.Email, row.DisplayName,
        row.DisplayNameAr, row.Department, SplitRoles(row.Roles), row.IsActive, row.CreatedAt, row.LastSignInAt);

    internal static IReadOnlyList<string> SplitRoles(string roles) => roles.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
}

/// <summary>Users table access: just-in-time provisioning from external providers, lookup, roles and activation.</summary>
public sealed class UserDirectory(PlatformDbContext db, IdentityOptions options, RoleCatalog roles, TimeProvider time)
{
    /// <summary>Creates the user on first sign-in, refreshes profile fields later. Roles are never taken from the provider.</summary>
    public async Task<PlatformUser> UpsertFromExternalAsync(string provider, ExternalIdentity identity, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(identity);
        var subject = identity.Subject.ToLowerInvariant();
        var row = await db.Users.FirstOrDefaultAsync(u => u.Provider == provider && u.Subject == subject, ct).ConfigureAwait(false);
        var now = time.GetUtcNow();
        if (row is null)
        {
            var initial = options.SeedRoles.TryGetValue(identity.UserName, out var seeded) ? seeded : options.DefaultRoles;
            row = new UserRow
            {
                Id = Guid.NewGuid(), Provider = provider, Subject = subject, UserName = UniqueName(identity.UserName, provider),
                Roles = string.Join(',', initial.Where(roles.Exists)), CreatedAt = now
            };
            db.Users.Add(row);
        }

        row.Email = identity.Email;
        row.DisplayName = identity.DisplayName;
        row.DisplayNameAr = identity.DisplayNameAr;
        row.Department = identity.Department;
        row.LastSignInAt = now;
        row.Version = Guid.NewGuid();
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return PlatformUser.From(row);
    }

    public async Task<PlatformUser?> FindAsync(Guid id, CancellationToken ct) =>
        await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == id, ct).ConfigureAwait(false) is { } row ? PlatformUser.From(row) : null;

    /// <summary>One page of users; null when the sort field is not allowed.</summary>
    public async Task<PagedResult<PlatformUser>?> ListAsync(string? search, PageQuery page, CancellationToken ct)
    {
        var query = db.Users.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
            query = query.Where(u => u.UserName.Contains(search) || u.DisplayName.Contains(search) || (u.Email != null && u.Email.Contains(search)));
        var desc = page.Descending(fallback: false);
        IOrderedQueryable<UserRow>? sorted = page.SortField("username") switch
        {
            "username" => query.SortBy(u => u.UserName, desc),
            "displayname" => query.SortBy(u => u.DisplayName, desc),
            "provider" => query.SortBy(u => u.Provider, desc),
            "lastsigninat" => query.SortBy(u => u.LastSignInAt, desc),
            "createdat" => query.SortBy(u => u.CreatedAt, desc),
            _ => null
        };
        return sorted is null ? null : await sorted.ThenBy(u => u.Id).ToPagedAsync(page, PlatformUser.From, ct).ConfigureAwait(false);
    }

    public async Task<PlatformUser?> SetRolesAsync(Guid id, IReadOnlyList<string> newRoles, CancellationToken ct)
    {
        if (await db.Users.FirstOrDefaultAsync(u => u.Id == id, ct).ConfigureAwait(false) is not { } row) return null;
        row.Roles = string.Join(',', newRoles.Distinct(StringComparer.Ordinal));
        row.Version = Guid.NewGuid();
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return PlatformUser.From(row);
    }

    public async Task<PlatformUser?> SetActiveAsync(Guid id, bool active, CancellationToken ct)
    {
        if (await db.Users.FirstOrDefaultAsync(u => u.Id == id, ct).ConfigureAwait(false) is not { } row) return null;
        row.IsActive = active;
        row.Version = Guid.NewGuid();
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
        return PlatformUser.From(row);
    }

    /// <summary>A local account and an external one may share a name; the external user then gets <c>name@provider</c>.</summary>
    private string UniqueName(string userName, string provider)
    {
        var name = userName.ToLowerInvariant();
        return db.Users.Any(u => u.UserName == name) ? $"{name}@{provider}" : name;
    }
}
