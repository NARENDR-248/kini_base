using System.Diagnostics;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Options;

namespace TalentSphereAPI.Services.Interview.Ai
{
    /// <summary>
    /// Configuration for Interview Coach AI evaluation (section "InterviewCoach:Ai").
    /// Off unless Enabled is true AND a model and an API key are configured. The key is read from
    /// InterviewCoach:Ai:ApiKey, falling back to OpenRouter:ApiKey; keep it in user-secrets or environment variables.
    /// </summary>
    public class InterviewAiOptions
    {
        public const string Section = "InterviewCoach:Ai";

        public bool Enabled { get; set; }
        public string Provider { get; set; } = "OpenRouter";
        public string? Model { get; set; }
        public string BaseUrl { get; set; } = "https://openrouter.ai/api/v1/chat/completions";
        public string? ApiKey { get; set; }
        public int TimeoutSeconds { get; set; } = 25;
        public int MaxOutputTokens { get; set; } = 700;
        public double Temperature { get; set; } = 0.1;
        /// <summary>Ask for a strict JSON schema (structured outputs). Turn off for models that only support JSON mode.</summary>
        public bool UseJsonSchema { get; set; } = true;
        /// <summary>Answers shorter than this are scored by the rubric only (nothing for the AI to judge).</summary>
        public int MinAnswerWords { get; set; } = 3;
        /// <summary>
        /// Extra attempts after a temporary provider failure (HTTP 408/429/500/502/503/504, a provider error with one of
        /// those codes, or a network error). 0 turns retrying off. All attempts share the one TimeoutSeconds budget.
        /// </summary>
        public int MaxRetries { get; set; } = 1;
        /// <summary>Wait before a retry, unless the provider's Retry-After asks for longer (capped at MaxRetryDelayMilliseconds).</summary>
        public int RetryDelayMilliseconds { get; set; } = 1000;
        public int MaxRetryDelayMilliseconds { get; set; } = 5000;
    }

    public sealed record AiChatRequest(
        string Model, string SystemPrompt, string UserPrompt, string SchemaName, JsonObject? JsonSchema,
        int MaxOutputTokens, double Temperature, TimeSpan Timeout)
    {
        /// <summary>Free text: no JSON mode and no schema (used by the Kini Copilot's written answers).</summary>
        public bool PlainText { get; init; }
    }

    public sealed record AiChatResult(bool Success, string? Content, string? Model, string? Error, long ElapsedMs)
    {
        public static AiChatResult Fail(string error, long ms) => new(false, null, null, error, ms);

        /// <summary>Token usage as reported by the provider (null when it reported none).</summary>
        public int? PromptTokens { get; init; }
        public int? CompletionTokens { get; init; }
        /// <summary>Cost in USD as reported by the provider; never estimated here.</summary>
        public decimal? CostUsd { get; init; }
    }

    /// <summary>A chat-completion provider. Implementations must not log prompts, answers or keys.</summary>
    public interface IAiChatProvider
    {
        string Name { get; }
        bool IsConfigured { get; }
        Task<AiChatResult> CompleteAsync(AiChatRequest request, CancellationToken ct = default);

        /// <summary>
        /// Like CompleteAsync, but hands the answer over in pieces as they arrive. The result's Content is the whole
        /// answer. Providers that cannot stream send it as one piece.
        /// </summary>
        async Task<AiChatResult> StreamAsync(AiChatRequest request, Func<string, Task> onDelta, CancellationToken ct = default)
        {
            var result = await CompleteAsync(request, ct);
            if (result.Success && !string.IsNullOrEmpty(result.Content)) await onDelta(result.Content);
            return result;
        }
    }

    /// <summary>
    /// OpenRouter (OpenAI-compatible chat completions). Headers are set per request (the shared HttpClient is
    /// never mutated). With a schema it requests structured output and asks OpenRouter to route only to
    /// providers that support it; without one it uses JSON mode.
    /// </summary>
    public class OpenRouterChatProvider : IAiChatProvider
    {
        private readonly HttpClient _http;
        private readonly InterviewAiOptions _options;
        private readonly string? _apiKey;
        private readonly ILogger<OpenRouterChatProvider> _logger;

        public OpenRouterChatProvider(HttpClient http, IOptions<InterviewAiOptions> options, IConfiguration configuration, ILogger<OpenRouterChatProvider> logger)
        {
            _http = http;
            _options = options.Value;
            _apiKey = string.IsNullOrWhiteSpace(_options.ApiKey) ? configuration["OpenRouter:ApiKey"] : _options.ApiKey;
            _logger = logger;
        }

        public string Name => "OpenRouter";
        public bool IsConfigured => !string.IsNullOrWhiteSpace(_apiKey) && Uri.TryCreate(_options.BaseUrl, UriKind.Absolute, out _);

        public Task<AiChatResult> CompleteAsync(AiChatRequest request, CancellationToken ct = default)
        {
            var watch = Stopwatch.StartNew();
            if (!IsConfigured) return Task.FromResult(AiChatResult.Fail("AI provider is not configured.", 0));
            var json = Body(request, stream: false);
            return RunWithRetryAsync(request, ct, watch, deadline => SendOnceAsync(json, request, deadline, ct, watch));
        }

        /// <summary>
        /// Streams the answer (server-sent events). A temporary failure is retried only while nothing has been
        /// passed to onDelta yet, so the reader never sees an answer twice.
        /// </summary>
        public Task<AiChatResult> StreamAsync(AiChatRequest request, Func<string, Task> onDelta, CancellationToken ct = default)
        {
            var watch = Stopwatch.StartNew();
            if (!IsConfigured) return Task.FromResult(AiChatResult.Fail("AI provider is not configured.", 0));
            var json = Body(request, stream: true);
            return RunWithRetryAsync(request, ct, watch, deadline => StreamOnceAsync(json, request, onDelta, deadline, ct, watch));
        }

        private static string Body(AiChatRequest request, bool stream)
        {
            var body = new JsonObject
            {
                ["model"] = request.Model,
                ["temperature"] = request.Temperature,
                ["max_tokens"] = request.MaxOutputTokens,
                ["messages"] = new JsonArray
                {
                    new JsonObject { ["role"] = "system", ["content"] = request.SystemPrompt },
                    new JsonObject { ["role"] = "user", ["content"] = request.UserPrompt },
                },
            };
            if (request.PlainText)
            {
                // No response_format: a written answer.
            }
            else if (request.JsonSchema != null)
            {
                body["response_format"] = new JsonObject
                {
                    ["type"] = "json_schema",
                    ["json_schema"] = new JsonObject { ["name"] = request.SchemaName, ["strict"] = true, ["schema"] = request.JsonSchema.DeepClone() },
                };
                body["provider"] = new JsonObject { ["require_parameters"] = true };
            }
            else
            {
                body["response_format"] = new JsonObject { ["type"] = "json_object" };
            }
            if (stream) body["stream"] = true;
            return body.ToJsonString();
        }

        private async Task<AiChatResult> RunWithRetryAsync(AiChatRequest request, CancellationToken ct, Stopwatch watch,
            Func<CancellationToken, Task<(AiChatResult Result, TimeSpan? RetryAfter)>> attemptOnce)
        {
            // One deadline for every attempt, so a retry never makes the student wait longer than TimeoutSeconds.
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
            deadline.CancelAfter(request.Timeout);
            var retries = Math.Max(0, _options.MaxRetries);
            for (var attempt = 0; ; attempt++)
            {
                var outcome = await attemptOnce(deadline.Token);
                if (outcome.Result.Success || outcome.RetryAfter == null || attempt >= retries)
                    return outcome.Result;

                var wait = outcome.RetryAfter.Value;
                var left = request.Timeout - watch.Elapsed;
                // Not worth it if the retry couldn't finish in time: give the rubric score now instead.
                if (left - wait < TimeSpan.FromSeconds(2))
                    return outcome.Result;
                _logger.LogWarning("AI request to {Provider} ({Model}) failed temporarily ({Error}); retrying in {Delay} ms.",
                    Name, request.Model, outcome.Result.Error, (int)wait.TotalMilliseconds);
                try
                {
                    await Task.Delay(wait, deadline.Token);
                }
                catch (OperationCanceledException) when (!ct.IsCancellationRequested)
                {
                    return AiChatResult.Fail("The AI provider timed out.", watch.ElapsedMilliseconds);
                }
            }
        }

        private static readonly HashSet<int> TemporaryStatuses = new() { 408, 429, 500, 502, 503, 504 };

        /// <summary>One request. RetryAfter is set only when the failure is temporary and worth trying again.</summary>
        private async Task<(AiChatResult Result, TimeSpan? RetryAfter)> SendOnceAsync(string json, AiChatRequest request, CancellationToken deadline, CancellationToken caller, Stopwatch watch)
        {
            using var message = new HttpRequestMessage(HttpMethod.Post, _options.BaseUrl)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json"),
            };
            message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _apiKey);
            message.Headers.TryAddWithoutValidation("X-Title", "Kini EduHub Interview Coach");

            try
            {
                using var response = await _http.SendAsync(message, deadline);
                // A handler that ignores cancellation can still answer after the deadline: that is a timeout too.
                deadline.ThrowIfCancellationRequested();
                var text = await response.Content.ReadAsStringAsync(deadline);
                var status = (int)response.StatusCode;
                if (!response.IsSuccessStatusCode)
                {
                    _logger.LogWarning("Interview AI request failed: {Status} from {Provider} ({Model}) after {Ms} ms.", status, Name, request.Model, watch.ElapsedMilliseconds);
                    return (AiChatResult.Fail($"Provider returned HTTP {status}.", watch.ElapsedMilliseconds),
                        TemporaryStatuses.Contains(status) ? Delay(response.Headers.RetryAfter) : null);
                }

                using var doc = JsonDocument.Parse(text);
                var root = doc.RootElement;
                if (root.TryGetProperty("error", out var err))
                {
                    // OpenRouter can answer 200 with an upstream error object; its code says whether it was temporary.
                    var code = err.TryGetProperty("code", out var c) && c.ValueKind == JsonValueKind.Number && c.TryGetInt32(out var n) ? n : 0;
                    _logger.LogWarning("Interview AI provider error {Code} from {Provider} ({Model}).", code, Name, request.Model);
                    var reason = err.TryGetProperty("message", out var m) ? $"Provider error: {m.GetString()}" : "Provider error.";
                    return (AiChatResult.Fail(reason, watch.ElapsedMilliseconds), TemporaryStatuses.Contains(code) ? Delay(null) : null);
                }
                var content = root.GetProperty("choices")[0].GetProperty("message").GetProperty("content").GetString();
                var model = root.TryGetProperty("model", out var mm) ? mm.GetString() : request.Model;
                _logger.LogInformation("Interview AI evaluation from {Provider} ({Model}) in {Ms} ms.", Name, model, watch.ElapsedMilliseconds);
                if (string.IsNullOrWhiteSpace(content))
                    return (AiChatResult.Fail("The provider returned an empty answer.", watch.ElapsedMilliseconds), null);
                var usage = Usage(root);
                return (new AiChatResult(true, content, model, null, watch.ElapsedMilliseconds)
                    { PromptTokens = usage.Prompt, CompletionTokens = usage.Completion, CostUsd = usage.Cost }, null);
            }
            catch (OperationCanceledException) when (!caller.IsCancellationRequested)
            {
                // The shared deadline has passed: no time left for another attempt.
                _logger.LogWarning("Interview AI request to {Provider} ({Model}) timed out after {Ms} ms.", Name, request.Model, watch.ElapsedMilliseconds);
                return (AiChatResult.Fail("The AI provider timed out.", watch.ElapsedMilliseconds), null);
            }
            catch (HttpRequestException ex)
            {
                // Connection reset, DNS failure and the like: usually temporary.
                _logger.LogWarning("Interview AI request to {Provider} ({Model}) failed: {Error}.", Name, request.Model, ex.GetType().Name);
                return (AiChatResult.Fail("The AI provider could not be reached or returned an unreadable response.", watch.ElapsedMilliseconds), Delay(null));
            }
            catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException or IndexOutOfRangeException)
            {
                _logger.LogWarning("Interview AI request to {Provider} ({Model}) failed: {Error}.", Name, request.Model, ex.GetType().Name);
                return (AiChatResult.Fail("The AI provider could not be reached or returned an unreadable response.", watch.ElapsedMilliseconds), null);
            }
        }

        private static (int? Prompt, int? Completion, decimal? Cost) Usage(JsonElement root)
        {
            if (!root.TryGetProperty("usage", out var u) || u.ValueKind != JsonValueKind.Object) return (null, null, null);
            static int? Int(JsonElement e, string name) => e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out var n) ? n : null;
            decimal? cost = u.TryGetProperty("cost", out var c) && c.ValueKind == JsonValueKind.Number && c.TryGetDecimal(out var d) ? d : null;
            return (Int(u, "prompt_tokens"), Int(u, "completion_tokens"), cost);
        }

        private async Task<(AiChatResult Result, TimeSpan? RetryAfter)> StreamOnceAsync(string json, AiChatRequest request, Func<string, Task> onDelta,
            CancellationToken deadline, CancellationToken caller, Stopwatch watch)
        {
            using var message = new HttpRequestMessage(HttpMethod.Post, _options.BaseUrl)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json"),
            };
            message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _apiKey);
            message.Headers.TryAddWithoutValidation("X-Title", "Kini EduHub");
            var sent = new StringBuilder();
            string? model = null;
            (int? Prompt, int? Completion, decimal? Cost) usage = (null, null, null);
            try
            {
                using var response = await _http.SendAsync(message, HttpCompletionOption.ResponseHeadersRead, deadline);
                deadline.ThrowIfCancellationRequested();
                var status = (int)response.StatusCode;
                if (!response.IsSuccessStatusCode)
                {
                    _logger.LogWarning("AI stream failed: {Status} from {Provider} ({Model}) after {Ms} ms.", status, Name, request.Model, watch.ElapsedMilliseconds);
                    return (AiChatResult.Fail($"Provider returned HTTP {status}.", watch.ElapsedMilliseconds),
                        TemporaryStatuses.Contains(status) ? Delay(response.Headers.RetryAfter) : null);
                }
                await using var stream = await response.Content.ReadAsStreamAsync(deadline);
                using var reader = new StreamReader(stream, Encoding.UTF8);
                while (true)
                {
                    var line = await reader.ReadLineAsync(deadline);
                    if (line == null) break;
                    if (!line.StartsWith("data:", StringComparison.Ordinal)) continue;   // blank lines and ": keep-alive" comments
                    var data = line[5..].Trim();
                    if (data == "[DONE]") break;
                    using var doc = JsonDocument.Parse(data);
                    var root = doc.RootElement;
                    if (root.TryGetProperty("error", out var err))
                    {
                        var code = err.TryGetProperty("code", out var c) && c.ValueKind == JsonValueKind.Number && c.TryGetInt32(out var n) ? n : 0;
                        _logger.LogWarning("AI stream provider error {Code} from {Provider} ({Model}).", code, Name, request.Model);
                        var reason = err.TryGetProperty("message", out var m) ? $"Provider error: {m.GetString()}" : "Provider error.";
                        // Retrying after part of the answer was shown would repeat it, so only before the first piece.
                        return (AiChatResult.Fail(reason, watch.ElapsedMilliseconds), sent.Length == 0 && TemporaryStatuses.Contains(code) ? Delay(null) : null);
                    }
                    if (root.TryGetProperty("model", out var mm) && mm.ValueKind == JsonValueKind.String) model = mm.GetString();
                    var u = Usage(root);
                    if (u.Prompt != null || u.Completion != null) usage = u;
                    if (root.TryGetProperty("choices", out var choices) && choices.ValueKind == JsonValueKind.Array && choices.GetArrayLength() > 0
                        && choices[0].TryGetProperty("delta", out var delta) && delta.TryGetProperty("content", out var piece)
                        && piece.ValueKind == JsonValueKind.String)
                    {
                        var text = piece.GetString();
                        if (!string.IsNullOrEmpty(text))
                        {
                            sent.Append(text);
                            await onDelta(text);
                        }
                    }
                }
                if (sent.Length == 0)
                    return (AiChatResult.Fail("The provider returned an empty answer.", watch.ElapsedMilliseconds), null);
                _logger.LogInformation("AI answer streamed from {Provider} ({Model}) in {Ms} ms.", Name, model ?? request.Model, watch.ElapsedMilliseconds);
                return (new AiChatResult(true, sent.ToString(), model ?? request.Model, null, watch.ElapsedMilliseconds)
                    { PromptTokens = usage.Prompt, CompletionTokens = usage.Completion, CostUsd = usage.Cost }, null);
            }
            catch (OperationCanceledException) when (!caller.IsCancellationRequested)
            {
                _logger.LogWarning("AI stream to {Provider} ({Model}) timed out after {Ms} ms.", Name, request.Model, watch.ElapsedMilliseconds);
                return (AiChatResult.Fail("The AI provider timed out.", watch.ElapsedMilliseconds) with { Content = sent.Length > 0 ? sent.ToString() : null }, null);
            }
            catch (HttpRequestException ex)
            {
                _logger.LogWarning("AI stream to {Provider} ({Model}) failed: {Error}.", Name, request.Model, ex.GetType().Name);
                return (AiChatResult.Fail("The AI provider could not be reached or returned an unreadable response.", watch.ElapsedMilliseconds) with
                    { Content = sent.Length > 0 ? sent.ToString() : null }, sent.Length == 0 ? Delay(null) : null);
            }
            catch (Exception ex) when (ex is JsonException or IOException)
            {
                _logger.LogWarning("AI stream to {Provider} ({Model}) failed: {Error}.", Name, request.Model, ex.GetType().Name);
                return (AiChatResult.Fail("The AI provider could not be reached or returned an unreadable response.", watch.ElapsedMilliseconds) with
                    { Content = sent.Length > 0 ? sent.ToString() : null }, null);
            }
        }

        /// <summary>The configured wait, or the provider's Retry-After when longer, capped.</summary>
        private TimeSpan Delay(RetryConditionHeaderValue? retryAfter)
        {
            var wait = TimeSpan.FromMilliseconds(Math.Max(0, _options.RetryDelayMilliseconds));
            var asked = retryAfter?.Delta ?? (retryAfter?.Date is { } at ? at - DateTimeOffset.UtcNow : (TimeSpan?)null);
            if (asked > wait) wait = asked.Value;
            var cap = TimeSpan.FromMilliseconds(Math.Max(0, _options.MaxRetryDelayMilliseconds));
            return wait > cap ? cap : wait;
        }
    }
}
