namespace Skeleton.Modules.Sample.Contracts;

/// <summary>What other modules may ask the Sample module. Implemented inside the module; registered in DI.</summary>
public interface IServiceRequestQueries
{
    Task<ServiceRequestSummary?> FindAsync(Guid id, CancellationToken cancellationToken);
}

public sealed record ServiceRequestSummary(Guid Id, string Reference, string Title, string Status);
