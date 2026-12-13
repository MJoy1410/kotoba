using System.Text;
using Kotoba.Application.Curriculum;
using Kotoba.Domain.Ai;

namespace Kotoba.Application.Ai;

// Knowledge-base admin plus the retrieval the tutor uses. The base is intentionally empty today:
// retrieval then returns an empty array without touching a provider and lesson Q&A still answers.
public sealed class AiKnowledgeUseCases(IAiKnowledgeStore store, IEnumerable<IAiEmbeddingProvider> embedders, IAiKeyStore keys)
{
    private const int TargetChunkChars = 900;
    private const int SplitParagraphChars = 1200;
    private const int MaxChunkChars = 3500;
    private const int MaxChunks = 200;
    private const int EmbedBatch = 32;
    private const int EmbedTimeoutSeconds = 60;

    public Task<CurriculumResult> SaveAsync(CurriculumActor actor, Guid? id, AiKnowledgeInput input, CancellationToken ct)
    {
        var title = AiText.Clean(input.Title);
        var source = AiText.Clean(input.Source);
        var level = AiText.Level(input.JlptLevel);
        var body = input.Body?.Trim();
        var errors = new Dictionary<string, string[]>();
        if (title is not { Length: >= 1 and <= 200 }) errors["title"] = ["Title must contain 1–200 characters."];
        if (source is not null && source.Length > 300) errors["source"] = ["Maximum 300 characters."];
        if (Kind(input.Kind) is null) errors["kind"] = ["Choose Grammar, Vocabulary, Kanji, Listening, ExamStrategy or Other."];
        if (input.JlptLevel is not null && level is null) errors["jlptLevel"] = ["Choose a level from N5 to N1."];
        if (body is not { Length: >= 1 and <= 200000 }) errors["body"] = ["The body must contain 1–200000 characters."];
        if (id.HasValue && (input.Version is null || input.Version == Guid.Empty)) errors["version"] = ["Version is required."];
        if (errors.Count > 0) return Task.FromResult(AiText.Invalid(errors));

        var lessonId = input.LessonId is { } value && value != Guid.Empty ? value : (Guid?)null;
        var chunks = Chunk(body!);
        if (chunks.Count == 0) return Task.FromResult(AiText.Invalid("body", "The body must contain readable text."));
        return store.SaveDocumentAsync(actor, id,
            new AiKnowledgeInput(title, source, input.Kind, level, lessonId, body, input.Version), chunks, ct);
    }

    public Task<CurriculumResult> ListAsync(CurriculumQuery query, CancellationToken ct)
        => query.Page is < 1 or > 100000 || query.PageSize is < 1 or > 100 || query.Query.Length > 100
            ? Task.FromResult(AiText.Invalid("query", "Invalid pagination or search."))
            : store.ListDocumentsAsync(query with { Query = query.Query.Trim() }, ct);

    public Task<CurriculumResult> ReadAsync(Guid id, CancellationToken ct)
        => id == Guid.Empty ? Task.FromResult(AiText.Fail("ai.not_found")) : store.ReadDocumentAsync(id, ct);

    public Task<CurriculumResult> TransitionAsync(CurriculumActor actor, Guid id, string action, Guid? version, CancellationToken ct)
    {
        if (id == Guid.Empty) return Task.FromResult(AiText.Fail("ai.not_found"));
        if (version is null || version == Guid.Empty) return Task.FromResult(AiText.Invalid("version", "Version is required."));
        if (action is not ("publish" or "unpublish" or "archive")) return Task.FromResult(AiText.Fail("ai.not_found"));
        return store.TransitionDocumentAsync(actor, id, action, version.Value, ct);
    }

    public async Task<CurriculumResult> EmbedAsync(CurriculumActor actor, Guid id, Guid? keyId, CancellationToken ct)
    {
        if (id == Guid.Empty) return AiText.Fail("ai.not_found");
        var read = await store.ReadDocumentAsync(id, ct);
        if (read.Error is not null) return read;
        if (read.Value is not AiKnowledgeDetailView detail) return AiText.Fail("ai.not_found");

        var pending = (await store.PendingEmbeddingChunksAsync(id, ct)).ToHashSet();
        var targets = detail.Chunks.Where(c => pending.Contains(c.Id) && !string.IsNullOrWhiteSpace(c.Content)).ToArray();
        if (targets.Length == 0) return read;

        var (embedder, credential) = await EmbedderAsync(actor.Id, keyId, ct);
        if (embedder is null || credential is null) return AiText.Fail("ai.not_configured");
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct);
        linked.CancelAfter(TimeSpan.FromSeconds(EmbedTimeoutSeconds));

        var saved = new List<(Guid ChunkId, float[] Embedding)>();
        for (var offset = 0; offset < targets.Length; offset += EmbedBatch)
        {
            var batch = targets.Skip(offset).Take(EmbedBatch).ToArray();
            float[][] vectors;
            try
            {
                vectors = await embedder.EmbedAsync(batch.Select(c => AiText.Limit(c.Content, 4000) ?? "").ToArray(), credential, linked.Token);
            }
            catch (AiProviderException ex) { return AiText.Fail(string.IsNullOrWhiteSpace(ex.Code) ? "ai.provider_error" : ex.Code); }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested) { return AiText.Fail("ai.timeout"); }
            catch (OperationCanceledException) { throw; }
            catch (Exception) { return AiText.Fail("ai.provider_error"); }
            for (var i = 0; i < batch.Length && i < vectors.Length; i++)
                if (vectors[i] is { Length: > 0 } vector) saved.Add((batch[i].Id, vector));
        }
        if (saved.Count == 0) return AiText.Fail("ai.invalid_output");
        var written = await store.SaveEmbeddingsAsync(id, embedder.Model, saved, ct);
        return written.Error is not null ? written : await store.ReadDocumentAsync(id, ct);
    }

    public async Task<AiRetrievedChunk[]> RetrieveAsync(Guid userId, AiRetrievalQuery query, Guid? keyId, CancellationToken ct)
    {
        var text = AiText.Limit(query.Text, 2000);
        if (text is null) return [];
        // Empty knowledge base: no provider call, no error, no fabricated citation.
        if (await store.ChunkCountAsync(ct) <= 0) return [];

        float[]? embedding = null;
        try
        {
            var (embedder, credential) = await EmbedderAsync(userId, keyId, ct);
            if (embedder is not null && credential is not null)
            {
                using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct);
                linked.CancelAfter(TimeSpan.FromSeconds(EmbedTimeoutSeconds));
                var vectors = await embedder.EmbedAsync([text], credential, linked.Token);
                if (vectors.Length > 0 && vectors[0] is { Length: > 0 } vector) embedding = vector;
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception) { embedding = null; }   // the store falls back to keyword search; never fail the learner's question

        var limit = Math.Clamp(query.Limit, 1, AiPrompts.MaxKnowledgeChunks);
        var found = await store.SearchAsync(query with { Text = text, Limit = limit }, embedding, ct);
        return found.Length <= limit ? found : found.Take(limit).ToArray();
    }

    // Splits the body on blank lines and packs whole paragraphs into chunks of about 900 characters.
    // A paragraph is only cut open when it alone exceeds 1200 characters, and then only at sentence punctuation.
    public static IReadOnlyList<AiChunkDraft> Chunk(string body)
    {
        var paragraphs = Paragraphs(body ?? "");
        var drafts = new List<AiChunkDraft>();
        var current = new StringBuilder();
        foreach (var paragraph in paragraphs)
        {
            if (drafts.Count >= MaxChunks) break;
            if (current.Length > 0 && current.Length + 2 + paragraph.Length > TargetChunkChars)
            {
                drafts.Add(Draft(drafts.Count, current.ToString()));
                current.Clear();
                if (drafts.Count >= MaxChunks) break;
            }
            if (current.Length > 0) current.Append("\n\n");
            current.Append(paragraph);
        }
        if (current.Length > 0 && drafts.Count < MaxChunks) drafts.Add(Draft(drafts.Count, current.ToString()));
        return drafts;
    }

    private static List<string> Paragraphs(string body)
    {
        var paragraphs = new List<string>();
        var block = new StringBuilder();
        foreach (var line in body.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n'))
        {
            if (line.Trim().Length == 0) { Flush(); continue; }
            if (block.Length > 0) block.Append('\n');
            block.Append(line.TrimEnd());
        }
        Flush();
        return paragraphs;

        void Flush()
        {
            var text = block.ToString().Trim();
            block.Clear();
            if (text.Length == 0) return;
            if (text.Length <= SplitParagraphChars) { paragraphs.Add(text); return; }
            paragraphs.AddRange(Sentences(text));
        }
    }

    private static List<string> Sentences(string paragraph)
    {
        var pieces = new List<string>();
        var current = new StringBuilder();
        var start = 0;
        for (var i = 0; i < paragraph.Length; i++)
        {
            if (paragraph[i] is not ('。' or '！' or '？' or '\n') && i != paragraph.Length - 1) continue;
            var sentence = paragraph[start..(i + 1)];
            start = i + 1;
            if (current.Length > 0 && current.Length + sentence.Length > TargetChunkChars)
            {
                pieces.Add(current.ToString().Trim());
                current.Clear();
            }
            current.Append(sentence);
            while (current.Length > MaxChunkChars)
            {
                pieces.Add(current.ToString(0, MaxChunkChars).Trim());
                current.Remove(0, MaxChunkChars);
            }
        }
        if (current.Length > 0) pieces.Add(current.ToString().Trim());
        return pieces.Where(p => p.Length > 0).ToList();
    }

    private static AiChunkDraft Draft(int ordinal, string content)
    {
        var text = content.Trim();
        if (text.Length > MaxChunkChars) text = text[..MaxChunkChars];
        var search = Normalize(text);
        // Japanese text averages close to two characters per model token, so chars/2 is a safe budgeting estimate.
        return new AiChunkDraft(ordinal, text, search, Math.Max(1, text.Length / 2));
    }

    private static string Normalize(string text)
    {
        string normalized;
        try { normalized = text.Normalize(NormalizationForm.FormKC); }
        catch (ArgumentException) { normalized = text; }
        normalized = normalized.ToLowerInvariant();
        return normalized.Length > 4000 ? normalized[..4000] : normalized;
    }

    private static AiKnowledgeKind? Kind(string? value) => value switch
    {
        "Grammar" => AiKnowledgeKind.Grammar,
        "Vocabulary" => AiKnowledgeKind.Vocabulary,
        "Kanji" => AiKnowledgeKind.Kanji,
        "Listening" => AiKnowledgeKind.Listening,
        "ExamStrategy" => AiKnowledgeKind.ExamStrategy,
        "Other" => AiKnowledgeKind.Other,
        _ => null,
    };

    private async Task<(IAiEmbeddingProvider? Embedder, AiCredential? Credential)> EmbedderAsync(Guid userId, Guid? keyId, CancellationToken ct)
    {
        var all = embedders as IAiEmbeddingProvider[] ?? embedders.ToArray();
        if (all.Length == 0) return (null, null);
        AiCredential? credential;
        // A key that no longer decrypts must not abort embedding: fall through to a keyless local provider.
        try { credential = await keys.ResolveAsync(userId, keyId, ct); }
        catch (AiProviderException) { credential = null; }
        var wanted = credential?.Provider;
        if (credential is not null && wanted is not null)
        {
            var match = all.FirstOrDefault(e => string.Equals(e.Provider, wanted, StringComparison.OrdinalIgnoreCase));
            if (match is not null) return (match, credential with { Model = match.Model });
        }
        // Without a learner key only a provider that needs none may be used: a locally running Ollama.
        var local = all.FirstOrDefault(e => string.Equals(e.Provider, AiProvider.Ollama.ToString(), StringComparison.OrdinalIgnoreCase));
        return local is null ? (null, null) : (local, new AiCredential(local.Provider, "", local.Model, null, null));
    }
}
