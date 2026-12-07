namespace Skeleton.BuildingBlocks;

/// <summary>
/// API versioning (ADR 0008): the major version is in the path, <c>/api/v{n}</c>. A breaking change gets a new version mapped next to the old
/// one; the old version keeps working until its announced end date. Non-breaking additions (new endpoints, new optional fields) stay in the version.
/// </summary>
public static class ApiVersions
{
    public const int Current = 1;

    public static string Prefix(int version) => $"/api/v{version}";
}

/// <summary>
/// Paging and sorting of a collection: <c>?page=1&amp;pageSize=20&amp;sort=-createdAt</c> (a leading <c>-</c> sorts descending).
/// Every collection that can grow returns a <see cref="PagedResult{T}"/>; the server caps the page size.
/// </summary>
public sealed record PageQuery(int? Page = null, int? PageSize = null, string? Sort = null)
{
    public const int DefaultPageSize = 20;
    public const int MaxPageSize = 100;

    public int Number => Math.Max(1, Page ?? 1);

    public int Size => Math.Clamp(PageSize ?? DefaultPageSize, 1, MaxPageSize);

    public int Skip => (Number - 1) * Size;

    /// <summary>The requested sort field (lower case, without the sign), or the fallback when none was requested.</summary>
    public string SortField(string fallback) =>
        string.IsNullOrWhiteSpace(Sort) ? fallback : Sort.TrimStart('-', '+').Trim().ToLowerInvariant();

    public bool Descending(bool fallback) => string.IsNullOrWhiteSpace(Sort) ? fallback : Sort.Trim().StartsWith('-');
}

/// <summary>One page of a collection, with the total for the pager.</summary>
public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Total, int Page, int PageSize);
