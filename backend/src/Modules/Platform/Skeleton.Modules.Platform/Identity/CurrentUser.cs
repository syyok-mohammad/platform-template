using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Skeleton.BuildingBlocks;

namespace Skeleton.Modules.Platform.Identity;

internal sealed class HttpCurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    private ClaimsPrincipal? Principal => accessor.HttpContext?.User;
    public Guid? UserId => Guid.TryParse(Principal?.FindFirstValue("sub"), out var id) ? id : null;
    public string UserName => Principal?.FindFirstValue("preferred_username") ?? "system";
    public string DisplayName => Principal?.FindFirstValue("name") ?? "System";
    public IReadOnlyCollection<string> Permissions => [.. Principal?.FindAll(BuildingBlocks.Permissions.ClaimType).Select(c => c.Value) ?? []];
    public bool Has(string permission) => Principal?.HasClaim(BuildingBlocks.Permissions.ClaimType, permission) == true;
}
