using System.Diagnostics;
using System.Net;
using Kotoba.Application.Curriculum;
using Kotoba.Domain.Ai;

namespace Kotoba.Application.Ai;

// BYOK: the learner pastes a provider key in the UI. The raw key is validated here, handed straight to the
// store for encryption, and never written to a result, a log record or an error message.
public sealed class AiKeyUseCases(IAiKeyStore keys, IAiKeyCipher cipher, IEnumerable<IAiCompletionProvider> providers,
    IAiSessionStore sessions, IAiKnowledgeStore knowledge, AiOptions options)
{
    public Task<CurriculumResult> SaveAsync(CurriculumActor actor, AiKeyInput input, CancellationToken ct)
    {
        var provider = Provider(input.Provider);
        var label = AiText.Clean(input.Label);
        var apiKey = input.ApiKey?.Trim();
        var model = AiText.Clean(input.Model);
        var baseUrl = AiText.Clean(input.BaseUrl);
        var needsKey = provider is null || RequiresKey(provider.Value);
        var errors = new Dictionary<string, string[]>();
        if (provider is null) errors["provider"] = ["Choose Gemini, Ollama or OpenAiCompatible."];
        if (label is not { Length: >= 1 and <= 60 }) errors["label"] = ["Label must contain 1–60 characters."];
        if (needsKey && (apiKey is not { Length: >= 8 and <= 400 } || apiKey.Any(c => char.IsWhiteSpace(c) || char.IsControl(c))))
            errors["apiKey"] = ["Paste the provider key: 8–400 characters, no spaces or control characters."];
        if (model is not null && (model.Length > 120 || !model.All(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '_' or ':' or '-' or '/')))
            errors["model"] = ["Use letters, digits and . _ : - / up to 120 characters."];

        Uri? uri = null;
        if (baseUrl is not null && (baseUrl.Length > 300 || !Uri.TryCreate(baseUrl, UriKind.Absolute, out uri)
            || uri.Scheme is not ("http" or "https")))
        {
            uri = null;
            errors["baseUrl"] = ["Use an absolute http or https URL of at most 300 characters."];
        }
        if (provider is AiProvider.OpenAiCompatible && uri is null && !errors.ContainsKey("baseUrl"))
            errors["baseUrl"] = ["An OpenAI-compatible endpoint needs its base URL."];
        // Sending learner text to an arbitrary remote host labelled "local" would be a silent cloud send.
        if (provider is AiProvider.Ollama && uri is not null && !Local(uri))
            errors["baseUrl"] = ["Ollama must run on this machine or on a private network address."];
        if (errors.Count > 0) return Task.FromResult(AiText.Invalid(errors));
        if (!cipher.Enabled) return Task.FromResult(AiText.Fail("ai.key_storage_unavailable"));

        return keys.SaveKeyAsync(actor, new AiKeyInput(provider!.Value.ToString(), label, needsKey ? apiKey : apiKey ?? "",
            model, uri?.ToString()), ct);
    }

    public Task<CurriculumResult> ListAsync(CurriculumActor actor, CancellationToken ct) => keys.ListKeysAsync(actor, ct);

    public Task<CurriculumResult> RevokeAsync(CurriculumActor actor, Guid id, CancellationToken ct)
        => id == Guid.Empty ? Task.FromResult(AiText.Fail("ai.not_found")) : keys.RevokeKeyAsync(actor, id, ct);

    // A key test calls the provider directly: it is a configuration probe, not a study request, so it does not
    // go through AiGateway. It still honours the daily limit and writes one ai_requests row.
    public async Task<CurriculumResult> TestAsync(CurriculumActor actor, Guid id, CancellationToken ct)
    {
        if (id == Guid.Empty) return AiText.Fail("ai.not_found");
        var read = await keys.ReadKeyAsync(actor, id, ct);
        if (read.Error is not null) return read;
        AiCredential? credential;
        // The probe exists to tell the learner why a key does not work, so a decryption failure is a result.
        try { credential = await keys.ResolveAsync(actor.Id, id, ct); }
        catch (AiProviderException ex) { return AiText.Fail(string.IsNullOrWhiteSpace(ex.Code) ? "ai.key_invalid" : ex.Code); }
        if (credential is null) return AiText.Fail("ai.not_found");
        var wanted = credential.Provider;
        var provider = All().FirstOrDefault(p => string.Equals(p.Provider, wanted, StringComparison.OrdinalIgnoreCase));
        if (provider is null) return AiText.Fail("ai.not_configured");
        if (await sessions.UsageTodayAsync(actor.Id, ct) >= options.DailyRequestLimit) return AiText.Fail("ai.limit_reached");

        var model = AiText.Limit(credential.Model, 120) ?? AiText.Limit(provider.DefaultModel, 120) ?? "";
        var prompt = new AiPrompt([new AiPromptMessage("system", AiPrompts.KeyTestSystem), new AiPromptMessage("user", AiPrompts.KeyTestUser)],
            true, 120, 0);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct);
        linked.CancelAfter(TimeSpan.FromSeconds(Math.Clamp(options.TimeoutSeconds, 5, 600)));
        var watch = Stopwatch.StartNew();
        string? error = null, sample = null;
        int? inputTokens = null, outputTokens = null;
        try
        {
            var completion = await provider.CompleteAsync(prompt, credential with { Model = model }, linked.Token);
            sample = AiText.Limit(completion.Text, 200);
            model = AiText.Limit(completion.Model, 120) ?? model;
            inputTokens = completion.InputTokens;
            outputTokens = completion.OutputTokens;
            if (sample is null) error = "ai.invalid_output";
        }
        catch (AiProviderException ex) { error = string.IsNullOrWhiteSpace(ex.Code) ? "ai.provider_error" : ex.Code; }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { error = "ai.timeout"; }
        catch (OperationCanceledException) { throw; }
        catch (Exception) { error = "ai.provider_error"; }
        watch.Stop();
        var latency = (int)Math.Min(watch.ElapsedMilliseconds, int.MaxValue);
        var ok = error is null;
        await LogAsync(actor.Id, provider.Provider, model, ok, error, latency, inputTokens, outputTokens, ct);
        if (ok) await TouchAsync(actor.Id, id, ct);
        return new CurriculumResult(new AiKeyTestResult(ok, provider.Provider, model, ok ? sample : null, error, latency));
    }

    public async Task<CurriculumResult> StatusAsync(CurriculumActor actor, CancellationToken ct)
    {
        var list = await keys.ListKeysAsync(actor, ct);
        var configured = Views(list.Value).Where(k => k.Active).Select(k => k.Provider)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var views = All().Select(p => new AiProviderView(p.Provider, p.DefaultModel, p.RequiresKey, p.ServerConfigured,
            configured.Contains(p.Provider), p.SuggestedModels ?? [])).ToArray();
        var chunks = await Count(ct);
        var used = await Used(actor.Id, ct);
        var usable = views.Any(v => v.UserConfigured || (v.ServerConfigured && !v.RequiresKey));
        return new CurriculumResult(new AiStatusView(views, usable, options.DailyRequestLimit, used,
            chunks > 0, chunks, cipher.Enabled));
    }

    private IAiCompletionProvider[] All() => providers as IAiCompletionProvider[] ?? providers.ToArray();

    private bool RequiresKey(AiProvider provider)
    {
        var registered = All().FirstOrDefault(p => string.Equals(p.Provider, provider.ToString(), StringComparison.OrdinalIgnoreCase));
        return registered?.RequiresKey ?? (provider is not AiProvider.Ollama);
    }

    private static AiProvider? Provider(string? value) => value switch
    {
        "Gemini" => AiProvider.Gemini,
        "Ollama" => AiProvider.Ollama,
        "OpenAiCompatible" => AiProvider.OpenAiCompatible,
        _ => null,
    };

    private static AiKeyView[] Views(object? value) => value switch
    {
        AiKeyView[] array => array,
        CurriculumPage<AiKeyView> page => page.Items,
        IEnumerable<AiKeyView> items => items.ToArray(),
        _ => [],
    };

    private static bool Local(Uri uri)
    {
        if (uri.IsLoopback) return true;
        var host = uri.Host.Trim('[', ']');
        if (IPAddress.TryParse(host, out var ip)) return Private(ip);
        return host.Equals("localhost", StringComparison.OrdinalIgnoreCase)
            || host.EndsWith(".localhost", StringComparison.OrdinalIgnoreCase)
            || host.Equals("host.docker.internal", StringComparison.OrdinalIgnoreCase)
            || host.EndsWith(".local", StringComparison.OrdinalIgnoreCase)
            || host.EndsWith(".internal", StringComparison.OrdinalIgnoreCase);
    }

    private static bool Private(IPAddress ip)
    {
        if (IPAddress.IsLoopback(ip)) return true;
        if (ip.IsIPv4MappedToIPv6) return Private(ip.MapToIPv4());
        var bytes = ip.GetAddressBytes();
        if (bytes.Length == 4)
            return bytes[0] == 10 || (bytes[0] == 172 && bytes[1] >= 16 && bytes[1] <= 31)
                || (bytes[0] == 192 && bytes[1] == 168) || (bytes[0] == 169 && bytes[1] == 254);
        return ip.IsIPv6LinkLocal || ip.IsIPv6UniqueLocal;
    }

    private async Task<int> Count(CancellationToken ct)
    {
        try { return await knowledge.ChunkCountAsync(ct); }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception) { return 0; }
    }

    private async Task<int> Used(Guid userId, CancellationToken ct)
    {
        try { return await sessions.UsageTodayAsync(userId, ct); }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception) { return 0; }
    }

    private async Task LogAsync(Guid userId, string provider, string model, bool ok, string? error, int latencyMs,
        int? inputTokens, int? outputTokens, CancellationToken ct)
    {
        try
        {
            await sessions.LogRequestAsync(new AiRequestRecord(userId, null, AiSessionKind.Correction.ToString(), provider,
                model, ok ? "Succeeded" : "Failed", AiText.Limit(error, 60), latencyMs, inputTokens, outputTokens,
                "keytest-" + Guid.NewGuid().ToString("N")), ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception) { /* bookkeeping must never fail the probe */ }
    }

    private async Task TouchAsync(Guid userId, Guid keyId, CancellationToken ct)
    {
        try { await keys.TouchKeyAsync(userId, keyId, ct); }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception) { /* last-used bookkeeping only */ }
    }
}
