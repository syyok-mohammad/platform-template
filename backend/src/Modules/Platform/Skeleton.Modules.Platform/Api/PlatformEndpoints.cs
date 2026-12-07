using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Skeleton.BuildingBlocks;
using Skeleton.Modules.Platform.Audit;
using Skeleton.Modules.Platform.Contracts;
using Skeleton.Modules.Platform.Identity;

namespace Skeleton.Modules.Platform.Api;

public sealed record SetRolesRequest(IReadOnlyList<string> Roles);

/// <summary><c>/api/v1/platform/*</c>: features (anonymous), users and roles, audit.</summary>
public static class PlatformEndpoints
{
    public static IEndpointRouteBuilder MapPlatformEndpoints(this IEndpointRouteBuilder api)
    {
        var platform = api.MapGroup("/platform").WithTags("platform");

        // What the portal may show: sign-in options, AI, SSO... Never secrets.
        platform.MapGet("/features", (IEnumerable<IFeatureDescriptor> features, ModuleCatalog modules) => Results.Ok(new
        {
            modules = modules.Modules.Select(m => m.Name),
            features = features.ToDictionary(f => f.Name, f => new { enabled = f.Enabled, settings = f.Settings })
        })).AllowAnonymous();

        var users = platform.MapGroup("/users").RequirePermission(PlatformPermissions.UsersManage);
        users.MapGet("/", async (string? search, [AsParameters] PageQuery page, UserAdministration admin, CancellationToken ct) =>
            await admin.ListAsync(search, page, ct) is { } result ? Results.Ok(result) : ApiProblem.Of("common.invalid_sort", StatusCodes.Status400BadRequest));
        users.MapPost("/", async (CreateLocalUserRequest body, UserAdministration admin, CancellationToken ct) =>
            AdminResponse(await admin.CreateLocalAsync(body, ct), created: true));
        users.MapPut("/{id:guid}/roles", async (Guid id, SetRolesRequest body, UserAdministration admin, CancellationToken ct) =>
            AdminResponse(await admin.SetRolesAsync(id, body.Roles, ct)));
        users.MapPost("/{id:guid}/reset-password", async (Guid id, UserAdministration admin, CancellationToken ct) => AdminResponse(await admin.ResetPasswordAsync(id, ct)));
        users.MapPost("/{id:guid}/unlock", async (Guid id, UserAdministration admin, CancellationToken ct) => AdminResponse(await admin.UnlockAsync(id, ct)));
        users.MapPost("/{id:guid}/reset-two-factor", async (Guid id, UserAdministration admin, CancellationToken ct) => AdminResponse(await admin.ResetTwoFactorAsync(id, ct)));
        users.MapPost("/{id:guid}/disable", async (Guid id, UserAdministration admin, CancellationToken ct) => AdminResponse(await admin.SetActiveAsync(id, false, ct)));
        users.MapPost("/{id:guid}/enable", async (Guid id, UserAdministration admin, CancellationToken ct) => AdminResponse(await admin.SetActiveAsync(id, true, ct)));
        users.MapGet("/directory", async (string term, IServiceProvider services, CancellationToken ct) =>
            services.GetService(typeof(IPeopleDirectory)) is IPeopleDirectory directory
                ? Results.Ok(await directory.SearchAsync(term, 10, ct))
                : ApiProblem.Of("directory.unavailable", StatusCodes.Status404NotFound));

        platform.MapGet("/roles", (RoleCatalog roles) => Results.Ok(roles.Grants.Select(g => new { role = g.Key, permissions = g.Value })))
            .RequirePermission(PlatformPermissions.UsersManage);

        platform.MapGet("/audit", async ([AsParameters] PageQuery page, AuditReader reader, CancellationToken ct) => Results.Ok(await reader.PageAsync(page, ct)))
            .RequirePermission(PlatformPermissions.AuditRead);
        return api;
    }

    internal static IResult AdminResponse(AdminResult result, bool created = false) => result.Outcome switch
    {
        AdminOutcome.Ok when result.Value is null => Results.NoContent(),
        AdminOutcome.Ok => created ? Results.Json(result.Value, statusCode: StatusCodes.Status201Created) : Results.Ok(result.Value),
        AdminOutcome.NotFound => ApiProblem.Of(result.Code ?? "user.not_found", StatusCodes.Status404NotFound),
        AdminOutcome.Conflict => ApiProblem.Of(result.Code ?? "conflict", StatusCodes.Status409Conflict),
        _ => ApiProblem.Of(result.Code ?? "validation", StatusCodes.Status400BadRequest, errors: result.Errors?.ToDictionary(kv => kv.Key, kv => kv.Value))
    };
}
