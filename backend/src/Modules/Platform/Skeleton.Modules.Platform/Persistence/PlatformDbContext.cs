using Microsoft.EntityFrameworkCore;

namespace Skeleton.Modules.Platform.Persistence;

/// <summary>Schema <c>platform</c>. Only this module reads or writes these tables.</summary>
public sealed class PlatformDbContext(DbContextOptions<PlatformDbContext> options) : DbContext(options)
{
    public const string Schema = "platform";

    public DbSet<UserRow> Users => Set<UserRow>();
    public DbSet<LocalCredentialRow> LocalCredentials => Set<LocalCredentialRow>();
    public DbSet<PasswordHistoryRow> PasswordHistory => Set<PasswordHistoryRow>();
    public DbSet<RecoveryCodeRow> RecoveryCodes => Set<RecoveryCodeRow>();
    public DbSet<RefreshTokenRow> RefreshTokens => Set<RefreshTokenRow>();
    public DbSet<AuditRow> AuditLog => Set<AuditRow>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);

        modelBuilder.Entity<UserRow>(e =>
        {
            e.ToTable("Users");
            e.HasKey(x => x.Id);
            e.Property(x => x.Provider).HasMaxLength(32);
            e.Property(x => x.Subject).HasMaxLength(256);
            e.Property(x => x.UserName).HasMaxLength(128);
            e.Property(x => x.Email).HasMaxLength(256);
            e.Property(x => x.DisplayName).HasMaxLength(256);
            e.Property(x => x.DisplayNameAr).HasMaxLength(256);
            e.Property(x => x.Department).HasMaxLength(256);
            e.Property(x => x.Roles).HasMaxLength(1024);
            e.HasIndex(x => new { x.Provider, x.Subject }).IsUnique();
            e.HasIndex(x => x.UserName).IsUnique();
            e.Property(x => x.Version).IsConcurrencyToken();
        });

        modelBuilder.Entity<LocalCredentialRow>(e =>
        {
            e.ToTable("LocalCredentials");
            e.HasKey(x => x.UserId);
            e.Property(x => x.PasswordHash).HasMaxLength(512);
            e.Property(x => x.AuthenticatorKey).HasMaxLength(1024);
            e.HasOne<UserRow>().WithOne().HasForeignKey<LocalCredentialRow>(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<PasswordHistoryRow>(e =>
        {
            e.ToTable("PasswordHistory");
            e.HasKey(x => x.Id);
            e.Property(x => x.PasswordHash).HasMaxLength(512);
            e.HasIndex(x => new { x.UserId, x.CreatedAt });
        });

        modelBuilder.Entity<RecoveryCodeRow>(e =>
        {
            e.ToTable("RecoveryCodes");
            e.HasKey(x => new { x.UserId, x.CodeHash });
            e.Property(x => x.CodeHash).HasMaxLength(64);
        });

        modelBuilder.Entity<RefreshTokenRow>(e =>
        {
            e.ToTable("RefreshTokens");
            e.HasKey(x => x.TokenHash);
            e.Property(x => x.TokenHash).HasMaxLength(64);
            e.Property(x => x.Amr).HasMaxLength(128);
            e.HasIndex(x => x.UserId);
        });

        modelBuilder.Entity<AuditRow>(e =>
        {
            e.ToTable("AuditLog");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedOnAdd();
            e.Property(x => x.Actor).HasMaxLength(128);
            e.Property(x => x.ActorType).HasMaxLength(16);
            e.Property(x => x.Action).HasMaxLength(128);
            e.Property(x => x.Target).HasMaxLength(256);
            e.Property(x => x.Details).HasMaxLength(2048);
            e.HasIndex(x => x.At);
        });
    }
}

public sealed class UserRow
{
    public Guid Id { get; set; }
    public string Provider { get; set; } = "";
    public string Subject { get; set; } = "";
    public string UserName { get; set; } = "";
    public string? Email { get; set; }
    public string DisplayName { get; set; } = "";
    public string? DisplayNameAr { get; set; }
    public string? Department { get; set; }

    /// <summary>Comma-separated platform role names.</summary>
    public string Roles { get; set; } = "";
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? LastSignInAt { get; set; }
    public Guid Version { get; set; } = Guid.NewGuid();
}

public sealed class LocalCredentialRow
{
    public Guid UserId { get; set; }
    public string PasswordHash { get; set; } = "";
    public bool MustChangePassword { get; set; }
    public int AccessFailedCount { get; set; }
    public DateTimeOffset? LockoutEnd { get; set; }
    public DateTimeOffset PasswordChangedAt { get; set; }
    public bool TwoFactorEnabled { get; set; }

    /// <summary>Encrypted with ASP.NET Data Protection.</summary>
    public string? AuthenticatorKey { get; set; }
    public long? LastTotpStep { get; set; }
}

public sealed class PasswordHistoryRow
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public string PasswordHash { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
}

public sealed class RecoveryCodeRow
{
    public Guid UserId { get; set; }
    public string CodeHash { get; set; } = "";
}

/// <summary>Keyed by the SHA-256 of the token; the token itself is never stored.</summary>
public sealed class RefreshTokenRow
{
    public string TokenHash { get; set; } = "";
    public Guid UserId { get; set; }
    public string Amr { get; set; } = "";
    public DateTimeOffset ExpiresAt { get; set; }
    public bool Used { get; set; }
}

public sealed class AuditRow
{
    public long Id { get; set; }
    public DateTimeOffset At { get; set; }
    public string Actor { get; set; } = "";
    public string ActorType { get; set; } = "";
    public string Action { get; set; } = "";
    public string? Target { get; set; }
    public string? Details { get; set; }
}
