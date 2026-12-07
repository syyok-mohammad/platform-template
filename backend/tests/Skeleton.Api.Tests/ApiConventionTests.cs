using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Skeleton.Api.Tests;

/// <summary>
/// REST conventions that every endpoint must follow (docs/architecture/index.html#api-rules, ADR 0008). They run against the real
/// endpoint table, so a new module is checked without writing anything.
/// </summary>
public sealed partial class ApiConventionTests
{
    // /api/v{n} then lower-case kebab-case segments or route parameters. No verbs like /getUsers, no upper case, no underscores.
    [GeneratedRegex(@"^/api/v\d+(/([a-z0-9]+(-[a-z0-9]+)*|\{[^}]+\}))*/?$")]
    private static partial Regex VersionedKebabRoute();

    private static readonly string[] Unversioned = ["/health/", "/openapi/"];

    private static IReadOnlyList<RouteEndpoint> Endpoints()
    {
        using var factory = new ApiFactory();
        _ = factory.Server;
        return [.. factory.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()];
    }

    [Fact]
    public void Every_endpoint_is_versioned_and_uses_kebab_case_resource_paths()
    {
        var offenders = Endpoints()
            .Select(e => e.RoutePattern.RawText ?? "")
            .Where(p => !Unversioned.Any(u => p.StartsWith(u, StringComparison.Ordinal)))
            .Where(p => !VersionedKebabRoute().IsMatch(p))
            .ToList();
        Assert.True(offenders.Count == 0, "Not versioned or not kebab-case: " + string.Join(", ", offenders));
    }

    [Fact]
    public void Every_endpoint_declares_who_may_call_it()
    {
        var offenders = Endpoints()
            .Where(e => !(e.RoutePattern.RawText ?? "").StartsWith("/openapi/", StringComparison.Ordinal))
            .Where(e => e.Metadata.GetMetadata<IAllowAnonymous>() is null && e.Metadata.GetOrderedMetadata<IAuthorizeData>().Count == 0)
            .Select(e => e.DisplayName)
            .ToList();
        Assert.True(offenders.Count == 0, "Add RequirePermission(...) or AllowAnonymous(): " + string.Join(", ", offenders));
    }

    [Fact]
    public void Endpoints_use_only_the_rest_verbs()
    {
        string[] allowed = [HttpMethods.Get, HttpMethods.Head, HttpMethods.Post, HttpMethods.Put, HttpMethods.Patch, HttpMethods.Delete];
        var offenders = Endpoints()
            .SelectMany(e => (e.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods ?? ["(any)"]).Select(m => (e.DisplayName, Method: m)))
            .Where(x => !allowed.Contains(x.Method))
            .ToList();
        Assert.True(offenders.Count == 0, "Map an explicit GET/POST/PUT/PATCH/DELETE: " + string.Join(", ", offenders));
    }
}
