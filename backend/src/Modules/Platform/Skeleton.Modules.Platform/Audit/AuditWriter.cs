using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Skeleton.BuildingBlocks;
using Skeleton.BuildingBlocks.Persistence;
using Skeleton.Modules.Platform.Persistence;

namespace Skeleton.Modules.Platform.Audit;

/// <summary>
/// Writes audit entries in their own scope, so an entry is kept even when the caller's unit of work fails. For tamper evidence,
/// add a hash chain (see SDLC's gov.AuditLogs) or ship entries to a SIEM.
/// </summary>
internal sealed class AuditWriter(IServiceScopeFactory scopes, TimeProvider time) : IAuditWriter
{
    public async Task WriteAsync(AuditEvent auditEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(auditEvent);
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        db.AuditLog.Add(new AuditRow
        {
            At = time.GetUtcNow(), Actor = auditEvent.Actor, ActorType = auditEvent.ActorType.ToString(), Action = auditEvent.Action,
            Target = auditEvent.Target, Details = auditEvent.Details
        });
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }
}

public sealed record AuditEntryDto(long Id, DateTimeOffset At, string Actor, string ActorType, string Action, string? Target, string? Details);

internal sealed class AuditReader(PlatformDbContext db)
{
    /// <summary>Newest first, paged.</summary>
    public Task<PagedResult<AuditEntryDto>> PageAsync(PageQuery page, CancellationToken ct) =>
        db.AuditLog.AsNoTracking().OrderByDescending(a => a.Id)
            .ToPagedAsync(page, a => new AuditEntryDto(a.Id, a.At, a.Actor, a.ActorType, a.Action, a.Target, a.Details), ct);
}
