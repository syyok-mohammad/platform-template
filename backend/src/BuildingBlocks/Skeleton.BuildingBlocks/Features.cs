namespace Skeleton.BuildingBlocks;

/// <summary>
/// A switchable capability the portal needs to know about (sign-in options, AI assistant, SSO...). Each module or integration
/// registers its own; <c>GET /api/v1/platform/features</c> returns them so the portal never bakes configuration into its build.
/// </summary>
public interface IFeatureDescriptor
{
    string Name { get; }
    bool Enabled { get; }

    /// <summary>Extra settings the portal may show (never secrets).</summary>
    IReadOnlyDictionary<string, object?> Settings { get; }
}

public sealed record FeatureDescriptor(string Name, bool Enabled, IReadOnlyDictionary<string, object?> Settings) : IFeatureDescriptor
{
    public FeatureDescriptor(string name, bool enabled) : this(name, enabled, new Dictionary<string, object?>()) { }
}
