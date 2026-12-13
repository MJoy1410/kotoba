using System.Diagnostics;
using Kotoba.Application.Curriculum;
using Kotoba.Domain.Ai;

namespace Kotoba.Application.Ai;

public sealed record AiGatewayResult<T>(T? Value, string Provider, string Model, int LatencyMs, string? Error);
public sealed record AiOptions(int DailyRequestLimit = 60, int SessionTurnLimit = 20, int HistoryTurns = 8,
    int MaxOutputTokens = 900, int TimeoutSeconds = 45, string? DefaultProvider = null);

// The single place that talks to a completion provider: idempotency, daily limit, credential choice,
// per-request timeout, one bounded retry, structured-output parsing and ai_requests logging.
public sealed class AiGateway(IEnumerable<IAiCompletionProvider> providers, IAiKeyStore keys,
    IAiSessionStore sessions, AiOptions options)
{
    // Retrying these would only burn quota or repeat the same rejection.
    private static readonly string[] Final = ["ai.key_invalid", "ai.quota", "ai.limit_reached", "ai.timeout", "ai.not_configured"];

    public AiOptions Options => options;

    public async Task<AiGatewayResult<T>> RunAsync<T>(CurriculumActor actor, AiSessionKind kind, Guid? sessionId,
        string? clientRequestId, Guid? keyId, AiPrompt prompt, Func<string, T?> parse, CancellationToken ct) where T : class
    {
        var requestId = AiText.Limit(clientRequestId, 64) ?? "";
        // A repeated client request id is the same submission arriving twice; it is already recorded in ai_requests.
        if (requestId.Length > 0 && await sessions.SeenRequestAsync(actor.Id, requestId, ct))
            return new AiGatewayResult<T>(null, "", "", 0, "ai.busy");
        if (await sessions.UsageTodayAsync(actor.Id, ct) >= options.DailyRequestLimit)
            return await FailAsync<T>(actor, sessionId, kind, "", "", requestId, "ai.limit_reached", 0, ct);

        var all = providers as IAiCompletionProvider[] ?? providers.ToArray();
        AiCredential? resolved;
        // Resolving decrypts the stored key: a rotated or tampered master key must read as ai.key_invalid,
        // not as an unhandled fault, and the attempt still belongs in ai_requests.
        try { resolved = await keys.ResolveAsync(actor.Id, keyId, ct); }
        catch (AiProviderException ex)
        {
            return await FailAsync<T>(actor, sessionId, kind, "", "", requestId,
                string.IsNullOrWhiteSpace(ex.Code) ? "ai.key_invalid" : ex.Code, 0, ct);
        }
        var wanted = resolved?.Provider;
        IAiCompletionProvider? provider = wanted is null ? null : all.FirstOrDefault(p => Same(p.Provider, wanted));
        AiCredential credential;
        if (provider is not null) credential = resolved!;
        else
        {
            // No learner key: fall back only to a provider that needs no key at all (a locally running Ollama).
            // Never spend a paid cloud provider the learner did not configure.
            var free = all.Where(p => p.ServerConfigured && !p.RequiresKey).ToArray();
            provider = free.FirstOrDefault(p => Same(p.Provider, options.DefaultProvider)) ?? free.FirstOrDefault();
            if (provider is null)
                return await FailAsync<T>(actor, sessionId, kind, "", "", requestId, "ai.not_configured", 0, ct);
            credential = new AiCredential(provider.Provider, "", provider.DefaultModel, null, null);
        }
        var model = AiText.Limit(credential.Model, 120) ?? AiText.Limit(provider.DefaultModel, 120) ?? "";
        credential = credential with { Model = model };

        using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct);
        linked.CancelAfter(TimeSpan.FromSeconds(Math.Clamp(options.TimeoutSeconds, 5, 600)));
        var watch = Stopwatch.StartNew();
        var attemptPrompt = prompt with { MaxOutputTokens = Math.Clamp(prompt.MaxOutputTokens, 64, 8000) };
        var error = "ai.invalid_output";
        for (var attempt = 0; attempt < 2; attempt++)
        {
            AiCompletion completion;
            try
            {
                completion = await provider.CompleteAsync(attemptPrompt, credential, linked.Token);
            }
            catch (AiProviderException ex)
            {
                error = string.IsNullOrWhiteSpace(ex.Code) ? "ai.provider_error" : ex.Code;
                if (attempt == 1 || Final.Contains(error)) break;
                continue;
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested) { error = "ai.timeout"; break; }
            catch (OperationCanceledException) { throw; }
            catch (Exception) { error = "ai.provider_error"; if (attempt == 1) break; continue; }

            var usedModel = AiText.Limit(completion.Model, 120) ?? model;
            var value = Safe(parse, completion.Text);
            if (value is not null)
            {
                watch.Stop();
                var ms = (int)Math.Min(watch.ElapsedMilliseconds, int.MaxValue);
                await LogAsync(actor, sessionId, kind, provider.Provider, usedModel, requestId, "Succeeded", null, ms,
                    completion.InputTokens, completion.OutputTokens, ct);
                if (credential.KeyId is { } usedKey) await TouchAsync(actor.Id, usedKey, ct);
                return new AiGatewayResult<T>(value, provider.Provider, usedModel, ms, null);
            }
            error = "ai.invalid_output";
            if (attempt == 0) attemptPrompt = Stricter(attemptPrompt);
        }
        watch.Stop();
        return await FailAsync<T>(actor, sessionId, kind, provider.Provider, model, requestId, error,
            (int)Math.Min(watch.ElapsedMilliseconds, int.MaxValue), ct);
    }

    private static AiPrompt Stricter(AiPrompt prompt)
    {
        var messages = new List<AiPromptMessage>(prompt.Messages) { new("user", AiPrompts.StricterRetry) };
        return prompt with { Messages = messages, Temperature = 0 };
    }

    private static T? Safe<T>(Func<string, T?> parse, string? text) where T : class
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        try { return parse(text); }
        catch (Exception) { return null; }
    }

    private static bool Same(string? left, string? right)
        => left is not null && right is not null && string.Equals(left, right, StringComparison.OrdinalIgnoreCase);

    private async Task<AiGatewayResult<T>> FailAsync<T>(CurriculumActor actor, Guid? sessionId, AiSessionKind kind,
        string provider, string model, string requestId, string error, int latencyMs, CancellationToken ct) where T : class
    {
        var status = error is "ai.limit_reached" or "ai.not_configured" ? "Rejected" : "Failed";
        await LogAsync(actor, sessionId, kind, provider, model, requestId, status, error, latencyMs, null, null, ct);
        return new AiGatewayResult<T>(null, provider, model, latencyMs, error);
    }

    // One ai_requests row per attempt, success and failure alike. The prompt text and the key never appear here.
    private async Task LogAsync(CurriculumActor actor, Guid? sessionId, AiSessionKind kind, string provider, string model,
        string requestId, string status, string? errorCode, int latencyMs, int? inputTokens, int? outputTokens, CancellationToken ct)
    {
        try
        {
            await sessions.LogRequestAsync(new AiRequestRecord(actor.Id, sessionId, kind.ToString(), provider, model,
                status, AiText.Limit(errorCode, 60), Math.Max(latencyMs, 0), inputTokens, outputTokens, requestId), ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception) { /* bookkeeping must never fail the learner's request */ }
    }

    private async Task TouchAsync(Guid userId, Guid keyId, CancellationToken ct)
    {
        try { await keys.TouchKeyAsync(userId, keyId, ct); }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception) { /* last-used bookkeeping only */ }
    }
}
