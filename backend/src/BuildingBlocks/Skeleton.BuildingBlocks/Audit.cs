namespace Skeleton.BuildingBlocks;

public enum AuditActorType { User, System, Agent }

/// <summary>What happened, by whom. The writer adds the time. Never put secrets, passwords or prompt text in <see cref="Details"/>.</summary>
public sealed record AuditEvent(string Actor, AuditActorType ActorType, string Action, string? Target, string? Details);

/// <summary>Append-only audit trail (stored by the Platform module).</summary>
public interface IAuditWriter
{
    Task WriteAsync(AuditEvent auditEvent, CancellationToken cancellationToken);
}
