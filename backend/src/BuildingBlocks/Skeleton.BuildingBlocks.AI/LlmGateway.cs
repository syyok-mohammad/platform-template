using System.ClientModel;
using System.ClientModel.Primitives;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OpenAI;

namespace Skeleton.BuildingBlocks.AI;

public enum LlmRole { System, User, Assistant }

public sealed record LlmMessage(LlmRole Role, string Content);

/// <summary>
/// One model call. <see cref="JsonSchema"/> asks for structured output; validate the answer against it before use, and keep untrusted
/// text (user input, documents) out of the system message.
/// </summary>
public sealed record LlmRequest(IReadOnlyList<LlmMessage> Messages, string Profile = "Default")
{
    public float? Temperature { get; init; } = 0.2f;
    public int? MaxOutputTokens { get; init; }
    public System.Text.Json.JsonElement? JsonSchema { get; init; }
    public string JsonSchemaName { get; init; } = "output";

    /// <summary>Who or what asked (feature name), for the call log and metrics. Never put prompt text here.</summary>
    public string Caller { get; init; } = "unknown";
}

public sealed record LlmResponse(string Text, string Model, long InputTokens, long OutputTokens, TimeSpan Duration);

public sealed class LlmUnavailableException : Exception
{
    public LlmUnavailableException() { }
    public LlmUnavailableException(string message) : base(message) { }
    public LlmUnavailableException(string message, Exception inner) : base(message, inner) { }
}

public sealed class LlmBudgetExceededException : Exception
{
    public LlmBudgetExceededException() { }
    public LlmBudgetExceededException(string message) : base(message) { }
    public LlmBudgetExceededException(string message, Exception inner) : base(message, inner) { }
}

/// <summary>The only way modules talk to a model.</summary>
public interface ILlmGateway
{
    bool Enabled { get; }

    Task<LlmResponse> CompleteAsync(LlmRequest request, CancellationToken cancellationToken);

    IAsyncEnumerable<string> StreamAsync(LlmRequest request, CancellationToken cancellationToken);
}

/// <summary>
/// Gateway policy around the chat pipeline: context-window check before the call, a bulkhead per profile, structured output, metrics
/// in the log (never prompt or completion text), transport failures surfaced as <see cref="LlmUnavailableException"/>.
/// </summary>
internal sealed partial class LlmGateway(IChatClientProvider clients, IOptions<LlmOptions> options, ILogger<LlmGateway> logger) : ILlmGateway
{
    private readonly ConcurrentDictionary<string, SemaphoreSlim> _bulkheads = new(StringComparer.OrdinalIgnoreCase);

    public bool Enabled => options.Value.Enabled;

    public async Task<LlmResponse> CompleteAsync(LlmRequest request, CancellationToken cancellationToken)
    {
        var (model, chatOptions, messages, estimated) = Prepare(request);
        var bulkhead = await EnterAsync(request.Profile, model, cancellationToken).ConfigureAwait(false);
        var started = Stopwatch.GetTimestamp();
        try
        {
            var response = await clients.For(request.Profile).GetResponseAsync(messages, chatOptions, cancellationToken).ConfigureAwait(false);
            var elapsed = Stopwatch.GetElapsedTime(started);
            var input = response.Usage?.InputTokenCount ?? estimated;
            var output = response.Usage?.OutputTokenCount ?? TokenEstimator.Estimate([response.Text]);
            LogCall(logger, request.Caller, model.Model, input, output, (long)elapsed.TotalMilliseconds);
            return new LlmResponse(ReasoningText.StripLeadingThinking(response.Text), response.ModelId ?? model.Model, input, output, elapsed);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            LogFailure(logger, ex, request.Caller, model.Model);
            throw new LlmUnavailableException($"Model {model.Model} is unavailable.", ex);
        }
        finally
        {
            bulkhead.Release();
        }
    }

    public async IAsyncEnumerable<string> StreamAsync(LlmRequest request, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var (model, chatOptions, messages, _) = Prepare(request);
        var bulkhead = await EnterAsync(request.Profile, model, cancellationToken).ConfigureAwait(false);
        try
        {
            await foreach (var update in clients.For(request.Profile).GetStreamingResponseAsync(messages, chatOptions, cancellationToken).ConfigureAwait(false))
            {
                if (!string.IsNullOrEmpty(update.Text)) yield return update.Text;
            }
        }
        finally
        {
            bulkhead.Release();
        }
    }

    private (LlmModelOptions Model, ChatOptions Options, List<ChatMessage> Messages, long Estimated) Prepare(LlmRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var o = options.Value;
        if (!o.Enabled) throw new LlmUnavailableException("AI is disabled (Llm:Enabled=false).");
        var model = o.Profiles.TryGetValue(request.Profile, out var m)
            ? m : throw new InvalidOperationException($"Llm:Profiles:{request.Profile} is not configured.");
        var maxOutput = request.MaxOutputTokens ?? model.DefaultMaxOutputTokens;
        var estimated = TokenEstimator.Estimate(request.Messages.Select(x => x.Content));
        if (estimated + maxOutput > model.ContextWindowTokens)
            throw new LlmBudgetExceededException($"Request needs ~{estimated} input + {maxOutput} output tokens; {model.Model} has {model.ContextWindowTokens}.");

        var chatOptions = new ChatOptions
        {
            ModelId = model.Model,
            Temperature = request.Temperature,
            MaxOutputTokens = maxOutput,
            ResponseFormat = request.JsonSchema is { } schema ? ChatResponseFormat.ForJsonSchema(schema, request.JsonSchemaName) : null
        };
        var messages = request.Messages.Select(x => new ChatMessage(x.Role switch
        {
            LlmRole.System => ChatRole.System,
            LlmRole.Assistant => ChatRole.Assistant,
            _ => ChatRole.User
        }, x.Content)).ToList();
        return (model, chatOptions, messages, estimated);
    }

    private async Task<SemaphoreSlim> EnterAsync(string profile, LlmModelOptions model, CancellationToken cancellationToken)
    {
        var bulkhead = _bulkheads.GetOrAdd(profile, _ => new SemaphoreSlim(model.MaxConcurrency, model.MaxConcurrency));
        if (!await bulkhead.WaitAsync(TimeSpan.FromSeconds(options.Value.QueueTimeoutSeconds), cancellationToken).ConfigureAwait(false))
            throw new LlmUnavailableException($"No free slot for profile {profile} within {options.Value.QueueTimeoutSeconds}s.");
        return bulkhead;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "LLM call by {Caller} on {Model}: {Input} in / {Output} out tokens, {Ms} ms")]
    private static partial void LogCall(ILogger logger, string caller, string model, long input, long output, long ms);

    [LoggerMessage(Level = LogLevel.Warning, Message = "LLM call by {Caller} on {Model} failed")]
    private static partial void LogFailure(ILogger logger, Exception ex, string caller, string model);
}

public interface IChatClientProvider
{
    IChatClient For(string profile);
}

/// <summary>
/// <c>Fake</c> → a deterministic echo; <c>Local</c> and <c>Vllm</c> → the same OpenAI-compatible pipeline (only URL and model differ),
/// over the "llm" HttpClient with the standard resilience handler. The SDK's own retries are off so retries happen in one place.
/// </summary>
internal sealed class RoutingChatClientProvider(IOptions<LlmOptions> options, IHttpClientFactory httpClients) : IChatClientProvider, IDisposable
{
    public const string HttpClientName = "llm";
    private readonly ConcurrentDictionary<string, IChatClient> _clients = new(StringComparer.OrdinalIgnoreCase);

    public IChatClient For(string profile) => _clients.GetOrAdd(profile, Create);

    private IChatClient Create(string profile)
    {
        var o = options.Value;
        var endpoint = o.Resolve(profile);
        if (endpoint.Provider == LlmProviders.Fake) return new FakeChatClient();

        var uri = new Uri(endpoint.BaseUrl!);
        if (!LlmOptions.IsOnPrem(uri, o.OnPremHosts))
            throw new InvalidOperationException($"Llm:Profiles:{profile}: {uri.Host} is not on-prem.");

        var sdkOptions = new OpenAIClientOptions
        {
            Endpoint = uri,
            Transport = new HttpClientPipelineTransport(httpClients.CreateClient(HttpClientName)),
            RetryPolicy = new ClientRetryPolicy(maxRetries: 0),
            NetworkTimeout = Timeout.InfiniteTimeSpan
        };
        return new OpenAI.Chat.ChatClient(endpoint.Model, new ApiKeyCredential(o.ResolveApiKey()), sdkOptions).AsIChatClient();
    }

    public void Dispose()
    {
        foreach (var client in _clients.Values) client.Dispose();
    }
}

/// <summary>Deterministic stand-in for a model: development, demos and tests without a GPU.</summary>
internal sealed class FakeChatClient : IChatClient
{
    public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
    {
        var list = messages.ToList();
        var question = list.LastOrDefault(m => m.Role == ChatRole.User)?.Text ?? string.Empty;
        var text = options?.ResponseFormat is ChatResponseFormatJson
            ? "{}"
            : $"[fake model] You asked: \"{question}\". Configure Llm:Provider=Local to use a real local model.";
        return Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, text))
        {
            ModelId = "fake",
            Usage = new UsageDetails { InputTokenCount = TokenEstimator.Estimate(list.Select(m => m.Text)), OutputTokenCount = TokenEstimator.Estimate([text]) }
        });
    }

    public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var response = await GetResponseAsync(messages, options, cancellationToken).ConfigureAwait(false);
        foreach (var word in response.Text.Split(' '))
        {
            await Task.Delay(20, cancellationToken).ConfigureAwait(false);
            yield return new ChatResponseUpdate(ChatRole.Assistant, word + " ");
        }
    }

    public object? GetService(Type serviceType, object? serviceKey = null) => serviceType.IsInstanceOfType(this) ? this : null;

    public void Dispose() { }
}

/// <summary>Reasoning models may put <c>&lt;think&gt;…&lt;/think&gt;</c> before the answer; only that leading block is removed.</summary>
public static class ReasoningText
{
    public static string StripLeadingThinking(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var trimmed = text.TrimStart();
        if (!trimmed.StartsWith("<think>", StringComparison.OrdinalIgnoreCase)) return text;
        var end = trimmed.IndexOf("</think>", StringComparison.OrdinalIgnoreCase);
        return end < 0 ? text : trimmed[(end + "</think>".Length)..].Trim();
    }
}

/// <summary>Conservative token estimate (Arabic tokenizes densely). For budget checks, not billing.</summary>
public static class TokenEstimator
{
    public static long Estimate(IEnumerable<string?> texts) => texts.Sum(t => (long)Math.Ceiling((t?.Length ?? 0) / 3.0)) + 8;
}
