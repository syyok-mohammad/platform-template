using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace Skeleton.BuildingBlocks;

/// <summary>
/// Endpoints require permissions, never role names, so roles can be re-shaped in configuration without touching code (ADR 0005).
/// A permission is <c>{module}.{action}</c>, e.g. <c>sample.write</c>. Tokens carry them as <c>perm</c> claims.
/// </summary>
public static class Permissions
{
    public const string ClaimType = "perm";

    /// <summary>Granting this to a role grants every permission (the administrator role).</summary>
    public const string All = "*";

    public static string Policy(string permission) => "perm:" + permission;

    /// <summary>Requires the permission on an endpoint or group.</summary>
    public static TBuilder RequirePermission<TBuilder>(this TBuilder builder, string permission) where TBuilder : IEndpointConventionBuilder =>
        builder.RequireAuthorization(Policy(permission));
}

/// <summary>The person (or system job) behind the current request.</summary>
public interface ICurrentUser
{
    Guid? UserId { get; }
    string UserName { get; }
    string DisplayName { get; }
    IReadOnlyCollection<string> Permissions { get; }
    bool Has(string permission);
}

/// <summary>Uniform error body: RFC 7807 problem details with a stable <c>code</c> the portal translates (docs/error-codes.md).</summary>
public static class ApiProblem
{
    public static IResult Of(string code, int status, string? detail = null, IDictionary<string, string[]>? errors = null)
    {
        var extensions = new Dictionary<string, object?> { ["code"] = code };
        if (errors is not null) extensions["errors"] = errors;
        return Results.Problem(statusCode: status, title: code, detail: detail, extensions: extensions);
    }

    public static IResult NotFound(string code = "common.not_found") => Of(code, StatusCodes.Status404NotFound);
}
