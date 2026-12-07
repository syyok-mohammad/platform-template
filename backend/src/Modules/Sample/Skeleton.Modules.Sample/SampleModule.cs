using System.Globalization;
using System.Net.Mail;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Skeleton.BuildingBlocks;
using Skeleton.BuildingBlocks.Persistence;
using Skeleton.Modules.Sample.Contracts;

namespace Skeleton.Modules.Sample;

public static class SamplePermissions
{
    public const string Read = "sample.read";
    public const string Write = "sample.write";
}

public sealed record ServiceRequestInput(
    string? Title, string? Description, RequestCategory? Category, RequestPriority? Priority, RequestStatus? Status, string? Channel,
    IReadOnlyList<string>? Tags, DateOnly? DueDate, decimal? EstimatedCost, int? Progress, bool NotifyByEmail, string? ContactEmail, string? ContactPhone);

public sealed record ServiceRequestDto(
    Guid Id, string Reference, string Title, string? Description, RequestCategory Category, RequestPriority Priority, RequestStatus Status, string? Channel,
    IReadOnlyList<string> Tags, DateOnly? DueDate, decimal? EstimatedCost, int Progress, bool NotifyByEmail, string? ContactEmail, string? ContactPhone,
    string RequestedBy, DateTimeOffset CreatedAt, DateTimeOffset? UpdatedAt);

public sealed record CountDto(string Key, int Count);

public sealed record StatsDto(IReadOnlyList<CountDto> ByStatus, IReadOnlyList<CountDto> ByCategory, IReadOnlyList<CountDto> ByPriority,
    IReadOnlyList<CountDto> PerMonth, int Total, decimal TotalEstimatedCost);

/// <summary>Sample module: service requests (CRUD with validation) and statistics for the charts page.</summary>
public sealed class SampleModule : IModule
{
    public string Name => "sample";

    public IReadOnlyList<string> Permissions => [SamplePermissions.Read, SamplePermissions.Write];

    public void Register(IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
    {
        services.AddModuleDbContext<SampleDbContext>(configuration, Name, SampleDbContext.Schema);
        services.AddScoped<IServiceRequestQueries, ServiceRequestQueries>();
    }

    public void MapEndpoints(IEndpointRouteBuilder api)
    {
        var group = api.MapGroup("/sample/requests").WithTags("sample");

        // Collection: filtered, sorted and paged in the database. Sort fields are a whitelist; anything else is a 400.
        group.MapGet("/", async (string? search, RequestStatus? status, [AsParameters] PageQuery page, SampleDbContext db, CancellationToken ct) =>
        {
            var query = db.Requests.AsNoTracking();
            if (status is { } s) query = query.Where(r => r.Status == s);
            if (!string.IsNullOrWhiteSpace(search)) query = query.Where(r => r.Title.Contains(search) || r.Reference.Contains(search));
            var desc = page.Descending(fallback: true);
            IOrderedQueryable<ServiceRequest>? sorted = page.SortField("createdat") switch
            {
                "createdat" => query.SortBy(r => r.CreatedAt, desc),
                "reference" => query.SortBy(r => r.Reference, desc),
                "title" => query.SortBy(r => r.Title, desc),
                "category" => query.SortBy(r => r.Category, desc),
                "priority" => query.SortBy(r => r.Priority, desc),
                "status" => query.SortBy(r => r.Status, desc),
                "estimatedcost" => query.SortBy(r => r.EstimatedCost, desc),
                "duedate" => query.SortBy(r => r.DueDate, desc),
                _ => null
            };
            if (sorted is null) return ApiProblem.Of("common.invalid_sort", StatusCodes.Status400BadRequest);
            return Results.Ok(await sorted.ThenBy(r => r.Id).ToPagedAsync(page, ToDto, ct));
        }).RequirePermission(SamplePermissions.Read);

        group.MapGet("/{id:guid}", async (Guid id, SampleDbContext db, CancellationToken ct) =>
            await db.Requests.AsNoTracking().FirstOrDefaultAsync(r => r.Id == id, ct) is { } row ? Results.Ok(ToDto(row)) : ApiProblem.NotFound("sample.not_found"))
            .RequirePermission(SamplePermissions.Read);

        group.MapGet("/stats", async (SampleDbContext db, CancellationToken ct) =>
        {
            // Small data sets: aggregate in memory so the same code runs on every provider. Push GROUP BY to SQL for real volumes.
            var rows = await db.Requests.AsNoTracking().Select(r => new { r.Status, r.Category, r.Priority, r.CreatedAt, r.EstimatedCost }).ToListAsync(ct);
            static IReadOnlyList<CountDto> Count<T>(IEnumerable<T> keys) where T : notnull =>
                [.. keys.GroupBy(k => k.ToString()!).Select(g => new CountDto(g.Key, g.Count())).OrderBy(c => c.Key, StringComparer.Ordinal)];
            var months = Enumerable.Range(0, 6).Select(i => DateTime.UtcNow.AddMonths(-5 + i).ToString("yyyy-MM", CultureInfo.InvariantCulture)).ToList();
            var perMonth = months.Select(m => new CountDto(m, rows.Count(r => r.CreatedAt.UtcDateTime.ToString("yyyy-MM", CultureInfo.InvariantCulture) == m))).ToList();
            return Results.Ok(new StatsDto(Count(rows.Select(r => r.Status)), Count(rows.Select(r => r.Category)), Count(rows.Select(r => r.Priority)),
                perMonth, rows.Count, rows.Sum(r => r.EstimatedCost ?? 0)));
        }).RequirePermission(SamplePermissions.Read);

        group.MapPost("/", async (ServiceRequestInput input, SampleDbContext db, ICurrentUser user, IAuditWriter audit, TimeProvider time, CancellationToken ct) =>
        {
            if (Validate(input) is { Count: > 0 } errors) return ApiProblem.Of("validation", StatusCodes.Status400BadRequest, errors: errors);
            var now = time.GetUtcNow();
            var row = new ServiceRequest { RequestedBy = user.UserName, CreatedAt = now, Reference = $"SR-{now:yyMMdd}-{Random.Shared.Next(1000, 9999)}" };
            Apply(row, input);
            db.Requests.Add(row);
            await db.SaveChangesAsync(ct);
            await audit.WriteAsync(new AuditEvent(user.UserName, AuditActorType.User, "sample.request_created", row.Reference, null), ct);
            return Results.Created($"{ApiVersions.Prefix(ApiVersions.Current)}/sample/requests/{row.Id}", ToDto(row));
        }).RequirePermission(SamplePermissions.Write);

        group.MapPut("/{id:guid}", async (Guid id, ServiceRequestInput input, SampleDbContext db, ICurrentUser user, IAuditWriter audit, TimeProvider time,
            CancellationToken ct) =>
        {
            if (await db.Requests.FirstOrDefaultAsync(r => r.Id == id, ct) is not { } row) return ApiProblem.NotFound("sample.not_found");
            if (Validate(input) is { Count: > 0 } errors) return ApiProblem.Of("validation", StatusCodes.Status400BadRequest, errors: errors);
            Apply(row, input);
            row.UpdatedAt = time.GetUtcNow();
            await db.SaveChangesAsync(ct);
            await audit.WriteAsync(new AuditEvent(user.UserName, AuditActorType.User, "sample.request_updated", row.Reference, null), ct);
            return Results.Ok(ToDto(row));
        }).RequirePermission(SamplePermissions.Write);

        group.MapDelete("/{id:guid}", async (Guid id, SampleDbContext db, ICurrentUser user, IAuditWriter audit, CancellationToken ct) =>
        {
            if (await db.Requests.FirstOrDefaultAsync(r => r.Id == id, ct) is not { } row) return ApiProblem.NotFound("sample.not_found");
            db.Requests.Remove(row);
            await db.SaveChangesAsync(ct);
            await audit.WriteAsync(new AuditEvent(user.UserName, AuditActorType.User, "sample.request_deleted", row.Reference, null), ct);
            return Results.NoContent();
        }).RequirePermission(SamplePermissions.Write);
    }

    /// <summary>Field → error codes. The portal shows the same rules client-side; the server is the authority.</summary>
    internal static Dictionary<string, string[]> Validate(ServiceRequestInput input)
    {
        var errors = new Dictionary<string, string[]>();
        if (string.IsNullOrWhiteSpace(input.Title)) errors["title"] = ["validation.required"];
        else if (input.Title.Length > 200) errors["title"] = ["validation.max_length"];
        if (input.Description is { Length: > 4000 }) errors["description"] = ["validation.max_length"];
        if (input.Category is null) errors["category"] = ["validation.required"];
        if (input.Priority is null) errors["priority"] = ["validation.required"];
        if (input.EstimatedCost is < 0) errors["estimatedCost"] = ["validation.min"];
        if (input.Progress is < 0 or > 100) errors["progress"] = ["validation.range"];
        if (input.NotifyByEmail && string.IsNullOrWhiteSpace(input.ContactEmail)) errors["contactEmail"] = ["validation.required"];
        if (!string.IsNullOrWhiteSpace(input.ContactEmail) && !MailAddress.TryCreate(input.ContactEmail, out _)) errors["contactEmail"] = ["validation.email"];
        if (input.Tags is { Count: > 10 }) errors["tags"] = ["validation.max_items"];
        return errors;
    }

    private static void Apply(ServiceRequest row, ServiceRequestInput input)
    {
        row.Title = input.Title!.Trim();
        row.Description = input.Description;
        row.Category = input.Category!.Value;
        row.Priority = input.Priority!.Value;
        row.Status = input.Status ?? RequestStatus.Submitted;
        row.Channel = input.Channel;
        row.Tags = input.Tags is { Count: > 0 } tags ? string.Join(',', tags.Select(t => t.Trim()).Where(t => t.Length > 0)) : null;
        row.DueDate = input.DueDate;
        row.EstimatedCost = input.EstimatedCost;
        row.Progress = input.Progress ?? 0;
        row.NotifyByEmail = input.NotifyByEmail;
        row.ContactEmail = input.ContactEmail;
        row.ContactPhone = input.ContactPhone;
    }

    internal static ServiceRequestDto ToDto(ServiceRequest r) => new(r.Id, r.Reference, r.Title, r.Description, r.Category, r.Priority, r.Status, r.Channel,
        r.Tags?.Split(',', StringSplitOptions.RemoveEmptyEntries) ?? [], r.DueDate, r.EstimatedCost, r.Progress, r.NotifyByEmail, r.ContactEmail, r.ContactPhone,
        r.RequestedBy, r.CreatedAt, r.UpdatedAt);
}

internal sealed class ServiceRequestQueries(SampleDbContext db) : IServiceRequestQueries
{
    public async Task<ServiceRequestSummary?> FindAsync(Guid id, CancellationToken cancellationToken) =>
        await db.Requests.AsNoTracking().Where(r => r.Id == id).Select(r => new ServiceRequestSummary(r.Id, r.Reference, r.Title, r.Status.ToString()))
            .FirstOrDefaultAsync(cancellationToken).ConfigureAwait(false);
}
