namespace Skeleton.BuildingBlocks.AI;

/// <summary>
/// Configuration section <c>Llm</c> (ADR 0006).
/// <code>
/// "Llm": { "Enabled": true, "Provider": "Local", "BaseUrl": "http://localhost:11434/v1",
///          "Profiles": { "Default": { "Model": "qwen3:8b" } } }
/// </code>
/// </summary>
public sealed class LlmOptions
{
    public const string Section = "Llm";

    /// <summary>False: no gateway calls are made and the portal hides AI features.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// <c>Fake</c> (deterministic, no model: development and tests), <c>Local</c> (Ollama, llama.cpp, LM Studio on an on-prem machine) or
    /// <c>Vllm</c> (the GPU server). A profile can override it.
    /// </summary>
    public string Provider { get; set; } = LlmProviders.Fake;

    /// <summary>OpenAI-compatible endpoint. Empty: the provider's default (<see cref="LlmProviders.DefaultBaseUrl"/>).</summary>
    public string? BaseUrl { get; set; }

    /// <summary>
    /// On-prem only: hosts, besides loopback, that a model endpoint may use. A leading dot (<c>.corp.internal</c>) also allows subdomains.
    /// Any other host is refused at startup, so a mistyped URL can never send data to a cloud API.
    /// </summary>
    public List<string> OnPremHosts { get; set; } = [];

    /// <summary>Prefer the environment variable below; never commit keys. Local runtimes usually need none.</summary>
    public string? ApiKey { get; set; }

    public string ApiKeyEnvironmentVariable { get; set; } = "LLM_API_KEY";

    /// <summary>Per attempt. A laptop model may need ~900.</summary>
    public int AttemptTimeoutSeconds { get; set; } = 240;

    public int MaxRetries { get; set; } = 2;

    /// <summary>How long a call may wait for a free slot in its profile's pool before failing fast.</summary>
    public int QueueTimeoutSeconds { get; set; } = 60;

    /// <summary>Logical profile → concrete model. Code asks for a profile (<c>Default</c>, <c>Reasoning</c>...), never a model name.</summary>
    public Dictionary<string, LlmModelOptions> Profiles { get; set; } = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Default"] = new() { Model = "qwen3:8b" }
    };

    public string ResolveApiKey() =>
        !string.IsNullOrEmpty(ApiKey) ? ApiKey : Environment.GetEnvironmentVariable(ApiKeyEnvironmentVariable) ?? "not-needed";

    public LlmEndpoint Resolve(string profile)
    {
        var model = Profiles.TryGetValue(profile, out var m) ? m : throw new InvalidOperationException($"Llm:Profiles:{profile} is not configured.");
        var provider = LlmProviders.Normalize(string.IsNullOrWhiteSpace(model.Provider) ? Provider : model.Provider)
            ?? throw new InvalidOperationException($"Llm:Profiles:{profile}: unknown provider '{model.Provider ?? Provider}'.");
        var baseUrl = provider == LlmProviders.Fake ? null : FirstSet(model.BaseUrl, BaseUrl) ?? LlmProviders.DefaultBaseUrl(provider);
        return new LlmEndpoint(profile, provider, baseUrl, model.Model);
    }

    /// <summary>Every configuration error, so startup reports them all at once.</summary>
    public IReadOnlyList<string> Validate()
    {
        var errors = new List<string>();
        if (!Enabled) return errors;
        if (LlmProviders.Normalize(Provider) is null)
            errors.Add($"Llm:Provider '{Provider}' is unknown; use {string.Join(", ", LlmProviders.Known)}.");
        if (Profiles.Count == 0) errors.Add("Llm:Profiles is empty.");
        if (AttemptTimeoutSeconds <= 0) errors.Add("Llm:AttemptTimeoutSeconds must be positive.");
        if (errors.Count > 0) return errors;

        foreach (var (name, model) in Profiles)
        {
            if (!string.IsNullOrWhiteSpace(model.Provider) && LlmProviders.Normalize(model.Provider) is null)
            {
                errors.Add($"Llm:Profiles:{name}:Provider '{model.Provider}' is unknown.");
                continue;
            }

            if (model.MaxConcurrency <= 0) errors.Add($"Llm:Profiles:{name}:MaxConcurrency must be positive.");
            var endpoint = Resolve(name);
            if (endpoint.Provider == LlmProviders.Fake) continue;
            if (string.IsNullOrWhiteSpace(model.Model)) errors.Add($"Llm:Profiles:{name}:Model is required for provider {endpoint.Provider}.");
            if (!Uri.TryCreate(endpoint.BaseUrl, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https"))
                errors.Add($"Llm:Profiles:{name}: '{endpoint.BaseUrl}' is not an http(s) URL.");
            else if (!IsOnPrem(uri, OnPremHosts))
                errors.Add($"Llm:Profiles:{name}: {uri.Host} is not on-prem. Use loopback or add the internal host to Llm:OnPremHosts.");
        }

        return errors;
    }

    public static bool IsOnPrem(Uri uri, IReadOnlyCollection<string> allowed)
    {
        ArgumentNullException.ThrowIfNull(uri);
        ArgumentNullException.ThrowIfNull(allowed);
        if (uri.IsLoopback) return true;
        var host = uri.IdnHost;
        return allowed.Where(a => !string.IsNullOrWhiteSpace(a)).Select(a => a.Trim()).Any(entry => entry.StartsWith('.')
            ? host.EndsWith(entry, StringComparison.OrdinalIgnoreCase) && host.Length > entry.Length
            : string.Equals(host, entry, StringComparison.OrdinalIgnoreCase));
    }

    private static string? FirstSet(params string?[] values) => values.FirstOrDefault(v => !string.IsNullOrWhiteSpace(v));
}

public sealed class LlmModelOptions
{
    /// <summary>The model name the server knows: Ollama's tag (<c>qwen3:8b</c>) or vLLM's <c>--served-model-name</c>.</summary>
    public string Model { get; set; } = string.Empty;

    public string? Provider { get; set; }

    public string? BaseUrl { get; set; }

    public int ContextWindowTokens { get; set; } = 32768;

    /// <summary>Bulkhead: concurrent calls allowed into this model.</summary>
    public int MaxConcurrency { get; set; } = 2;

    public int DefaultMaxOutputTokens { get; set; } = 2048;
}

public sealed record LlmEndpoint(string Profile, string Provider, string? BaseUrl, string Model);

public static class LlmProviders
{
    public const string Fake = "Fake";
    public const string Local = "Local";
    public const string Vllm = "Vllm";

    public static IReadOnlyList<string> Known { get; } = [Fake, Local, Vllm];

    public static string? Normalize(string? provider) => provider?.Trim().ToUpperInvariant() switch
    {
        "FAKE" => Fake,
        "LOCAL" or "OLLAMA" or "LMSTUDIO" or "LLAMACPP" => Local,
        "VLLM" or "OPENAICOMPATIBLE" => Vllm,
        _ => null
    };

    /// <summary>Ollama's and vLLM's usual ports. llama.cpp (<c>:8080</c>) and LM Studio (<c>:1234</c>) need an explicit BaseUrl.</summary>
    public static string DefaultBaseUrl(string provider) => provider == Local ? "http://localhost:11434/v1" : "http://localhost:8000/v1";
}
