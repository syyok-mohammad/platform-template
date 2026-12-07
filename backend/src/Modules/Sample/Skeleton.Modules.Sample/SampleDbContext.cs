using Microsoft.EntityFrameworkCore;

namespace Skeleton.Modules.Sample;

/// <summary>Schema <c>sample</c>.</summary>
public sealed class SampleDbContext(DbContextOptions<SampleDbContext> options) : DbContext(options)
{
    public const string Schema = "sample";

    public DbSet<ServiceRequest> Requests => Set<ServiceRequest>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.Entity<ServiceRequest>(e =>
        {
            e.ToTable("ServiceRequests");
            e.HasKey(x => x.Id);
            e.Property(x => x.Reference).HasMaxLength(20);
            e.HasIndex(x => x.Reference).IsUnique();
            e.Property(x => x.Title).HasMaxLength(200);
            e.Property(x => x.Description).HasMaxLength(4000);
            e.Property(x => x.Category).HasConversion<string>().HasMaxLength(32);
            e.Property(x => x.Priority).HasConversion<string>().HasMaxLength(16);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(16);
            e.Property(x => x.Channel).HasMaxLength(32);
            e.Property(x => x.Tags).HasMaxLength(512);
            e.Property(x => x.ContactEmail).HasMaxLength(256);
            e.Property(x => x.ContactPhone).HasMaxLength(32);
            e.Property(x => x.RequestedBy).HasMaxLength(128);
            e.Property(x => x.EstimatedCost).HasPrecision(18, 2);
            e.HasIndex(x => x.CreatedAt);
        });
    }
}

public enum RequestCategory { Access, Hardware, Software, Data, Other }

public enum RequestPriority { Low, Medium, High, Critical }

public enum RequestStatus { Draft, Submitted, InProgress, Completed, Rejected }

public sealed class ServiceRequest
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Reference { get; set; } = "";
    public string Title { get; set; } = "";
    public string? Description { get; set; }
    public RequestCategory Category { get; set; }
    public RequestPriority Priority { get; set; }
    public RequestStatus Status { get; set; } = RequestStatus.Submitted;
    public string? Channel { get; set; }

    /// <summary>Comma-separated.</summary>
    public string? Tags { get; set; }
    public DateOnly? DueDate { get; set; }
    public decimal? EstimatedCost { get; set; }
    public int Progress { get; set; }
    public bool NotifyByEmail { get; set; }
    public string? ContactEmail { get; set; }
    public string? ContactPhone { get; set; }
    public string RequestedBy { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? UpdatedAt { get; set; }
}
