using System.Data;
using System.Text;
using System.Text.Json;
using Kotoba.Application.Ai;
using Kotoba.Application.Curriculum;
using Kotoba.Domain.Ai;
using Kotoba.Domain.Curriculum;
using Kotoba.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace Kotoba.Infrastructure.Ai;

// Single store behind IAiKeyStore, IAiSessionStore, IAiKnowledgeStore and IAiLessonContext, in the
// shape of CurriculumStore: transactions around multi-statement work, Guid Version as the optimistic
// concurrency token, unique-violation codes instead of pre-checks. Key material is only ever
// decrypted inside ResolveAsync and never reaches a view, a log or an exception message.
public sealed class AiStore(KotobaDbContext db, IAiKeyCipher cipher, ILogger<AiStore> logger,
    IEnumerable<IAiCompletionProvider> providers) : IAiKeyStore, IAiSessionStore, IAiKnowledgeStore, IAiLessonContext
{
    private const int CandidateChunks = 500;
    private const int VocabularyLines = 40;
    private const int GrammarLines = 12;
    private const int QueryTokens = 12;
    private static readonly JsonSerializerOptions Serializer = new(JsonSerializerDefaults.Web);

    private DbSet<AiProviderKey> Keys => db.Set<AiProviderKey>();
    private DbSet<AiSession> Sessions => db.Set<AiSession>();
    private DbSet<AiMessage> Messages => db.Set<AiMessage>();
    private DbSet<AiRequestLog> Requests => db.Set<AiRequestLog>();
    private DbSet<AiKnowledgeDocument> Documents => db.Set<AiKnowledgeDocument>();
    private DbSet<AiKnowledgeChunk> Chunks => db.Set<AiKnowledgeChunk>();

    // ---------- provider keys ----------

    public async Task<CurriculumResult> SaveKeyAsync(CurriculumActor actor, AiKeyInput input, CancellationToken ct)
    {
        if (!Enum.TryParse<AiProvider>(input.Provider, out var provider)) return new(Error: "validation_failed");
        (string CipherText, string Nonce, string Tag, string Fingerprint, string Hint) secret;
        try { secret = cipher.Protect(input.ApiKey ?? "", actor.Id); }
        catch (AiProviderException ex) { return new(Error: ex.Code); }
        var row = new AiProviderKey
        {
            UserId = actor.Id,
            Provider = provider,
            Label = Truncate(string.IsNullOrWhiteSpace(input.Label) ? provider.ToString() : input.Label.Trim(), 60),
            CipherText = secret.CipherText,
            Nonce = secret.Nonce,
            Tag = secret.Tag,
            Fingerprint = secret.Fingerprint,
            Hint = secret.Hint,
            Model = Truncate(string.IsNullOrWhiteSpace(input.Model) ? DefaultModel(provider) : input.Model.Trim(), 120),
            BaseUrl = provider == AiProvider.Gemini ? null : Optional(input.BaseUrl, 300),
        };
        Keys.Add(row);
        try { await db.SaveChangesAsync(ct); }
        // The unique (user_id, fingerprint) index decides, so two parallel saves cannot both win.
        catch (DbUpdateException ex) when (Unique(ex)) { db.Entry(row).State = EntityState.Detached; return Error("key_duplicate"); }
        return new(View(row));
    }

    public async Task<CurriculumResult> ListKeysAsync(CurriculumActor actor, CancellationToken ct)
    {
        var rows = await Keys.AsNoTracking().Where(k => k.UserId == actor.Id && k.RevokedAt == null)
            .OrderByDescending(k => k.CreatedAt).ThenBy(k => k.Id).ToArrayAsync(ct);
        return new(rows.Select(View).ToArray());
    }

    public async Task<CurriculumResult> ReadKeyAsync(CurriculumActor actor, Guid id, CancellationToken ct)
    {
        // A key of another user is reported as missing: confirming the row would leak that it exists.
        var row = await Keys.AsNoTracking().SingleOrDefaultAsync(k => k.Id == id && k.UserId == actor.Id && k.RevokedAt == null, ct);
        return row is null ? Error("not_found") : new(View(row));
    }

    public async Task<CurriculumResult> RevokeKeyAsync(CurriculumActor actor, Guid id, CancellationToken ct)
    {
        var row = await Keys.SingleOrDefaultAsync(k => k.Id == id && k.UserId == actor.Id, ct);
        if (row is null) return Error("not_found");
        // Soft delete: the ai_requests rows keep pointing at a key that still exists.
        if (row.RevokedAt is not null) return new(View(row));
        row.RevokedAt = DateTime.UtcNow;
        row.Version = Guid.NewGuid();
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException) { return Error("conflict"); }
        return new(View(row));
    }

    public async Task<AiCredential?> ResolveAsync(Guid userId, Guid? keyId, CancellationToken ct)
    {
        var source = Keys.AsNoTracking().Where(k => k.UserId == userId && k.RevokedAt == null);
        if (keyId.HasValue) source = source.Where(k => k.Id == keyId.Value);
        var row = await source.OrderByDescending(k => k.LastUsedAt ?? k.CreatedAt).ThenByDescending(k => k.CreatedAt)
            .ThenBy(k => k.Id).FirstOrDefaultAsync(ct);
        return row is null ? null : new(row.Provider.ToString(), cipher.Unprotect(row.CipherText, row.Nonce, row.Tag, row.UserId), row.Model, row.BaseUrl, row.Id);
    }

    public async Task TouchKeyAsync(Guid userId, Guid keyId, CancellationToken ct)
    {
        var row = await Keys.SingleOrDefaultAsync(k => k.Id == keyId && k.UserId == userId && k.RevokedAt == null, ct);
        if (row is null) return;
        row.LastUsedAt = DateTime.UtcNow;
        // A concurrent revoke wins; a last-used stamp is never worth failing the learner's request.
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException) { db.Entry(row).State = EntityState.Detached; }
    }

    private string DefaultModel(AiProvider provider)
    {
        var name = provider.ToString();
        return providers.FirstOrDefault(p => p.Provider == name)?.DefaultModel ?? "";
    }

    private static AiKeyView View(AiProviderKey k) =>
        new(k.Id, k.Provider.ToString(), k.Label, k.Model, k.BaseUrl, k.Hint, k.RevokedAt is null, k.CreatedAt, k.LastUsedAt);

    // ---------- sessions ----------

    public async Task<CurriculumResult> CreateSessionAsync(CurriculumActor actor, AiSessionInput input, CancellationToken ct)
    {
        if (!Enum.TryParse<AiSessionKind>(input.Kind, out var kind)) return new(Error: "validation_failed");
        var row = new AiSession
        {
            UserId = actor.Id,
            Kind = kind,
            Topic = Optional(input.Topic, 120),
            JlptLevel = Optional(input.JlptLevel, 2),
            LessonId = input.LessonId,
            Voice = input.Voice,
        };
        Sessions.Add(row);
        await db.SaveChangesAsync(ct);
        return new(View(row));
    }

    public async Task<CurriculumResult> ListSessionsAsync(CurriculumActor actor, CurriculumQuery query, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        var source = Sessions.AsNoTracking().Where(s => s.UserId == actor.Id);
        if (query.Kind is not null && Enum.TryParse<AiSessionKind>(query.Kind, out var kind)) source = source.Where(s => s.Kind == kind);
        var total = await source.CountAsync(ct);
        var rows = await source.OrderByDescending(s => s.UpdatedAt).ThenBy(s => s.Id)
            .Skip((query.Page - 1) * query.PageSize).Take(query.PageSize).ToArrayAsync(ct);
        await tx.CommitAsync(ct);
        return new(new CurriculumPage<AiSessionView>(rows.Select(View).ToArray(), query.Page, query.PageSize, total));
    }

    public async Task<CurriculumResult> ReadSessionAsync(CurriculumActor actor, Guid id, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        var session = await Sessions.AsNoTracking().SingleOrDefaultAsync(s => s.Id == id && s.UserId == actor.Id, ct);
        if (session is null) return Error("not_found");
        var messages = await MessageViewsAsync(id, ct);
        await tx.CommitAsync(ct);
        return new(new AiSessionDetailView(View(session), messages));
    }

    public async Task<CurriculumResult> AppendTurnAsync(CurriculumActor actor, Guid sessionId, string userText,
        string assistantText, string? structuredJson, string provider, string model, int latencyMs, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var session = await Sessions.SingleOrDefaultAsync(s => s.Id == sessionId && s.UserId == actor.Id, ct);
        if (session is null) return Error("not_found");
        if (session.ClosedAt is not null) return Error("session_closed");
        var last = await Messages.Where(m => m.SessionId == sessionId).MaxAsync(m => (int?)m.SortOrder, ct) ?? -1;
        var user = new AiMessage { SessionId = sessionId, Role = AiMessageRole.User, Content = Truncate(userText, 8000), SortOrder = last + 1 };
        var assistant = new AiMessage
        {
            SessionId = sessionId,
            Role = AiMessageRole.Assistant,
            Content = Truncate(assistantText, 8000),
            // Truncated JSON would be worse than no JSON at all.
            StructuredJson = structuredJson is { Length: > 0 and <= 12000 } ? structuredJson : null,
            SortOrder = last + 2,
            Provider = Enum.TryParse<AiProvider>(provider, out var parsed) ? (AiProvider?)parsed : null,
            Model = Optional(model, 120),
            LatencyMs = latencyMs < 0 ? null : (int?)latencyMs,
        };
        Messages.AddRange(user, assistant);
        session.TurnCount += 1;
        session.UpdatedAt = DateTime.UtcNow;
        session.Version = Guid.NewGuid();
        try
        {
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        // The unique (session_id, sort_order) index rejects a concurrent double submit.
        catch (DbUpdateException ex) when (Unique(ex)) { return Error("busy"); }
        catch (DbUpdateConcurrencyException) { return Error("busy"); }
        return new(new AiSessionDetailView(View(session), [View(user), View(assistant)]));
    }

    public async Task<CurriculumResult> CloseSessionAsync(CurriculumActor actor, Guid sessionId, AiSessionFeedback feedback, CancellationToken ct)
    {
        var session = await Sessions.SingleOrDefaultAsync(s => s.Id == sessionId && s.UserId == actor.Id, ct);
        if (session is null) return Error("not_found");
        if (session.ClosedAt is not null) return new(View(session));
        session.FeedbackJson = Feedback(feedback);
        session.ClosedAt = DateTime.UtcNow;
        session.UpdatedAt = session.ClosedAt.Value;
        session.Version = Guid.NewGuid();
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException) { return Error("conflict"); }
        return new(View(session));
    }

    public async Task<(AiSessionView Session, AiPromptMessage[] History)?> SessionContextAsync(Guid userId, Guid sessionId,
        int maxTurns, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        var session = await Sessions.AsNoTracking().SingleOrDefaultAsync(s => s.Id == sessionId && s.UserId == userId, ct);
        if (session is null) return null;
        var rows = await Messages.AsNoTracking().Where(m => m.SessionId == sessionId)
            .OrderByDescending(m => m.SortOrder)
            .Select(m => new { m.Role, m.Content, m.SortOrder })
            .Take(Math.Clamp(maxTurns, 1, 50) * 2).ToArrayAsync(ct);
        await tx.CommitAsync(ct);
        var history = rows.OrderBy(m => m.SortOrder)
            .Select(m => new AiPromptMessage(m.Role == AiMessageRole.User ? "user" : "assistant", m.Content)).ToArray();
        return (View(session), history);
    }

    public async Task LogRequestAsync(AiRequestRecord record, CancellationToken ct)
    {
        var row = new AiRequestLog
        {
            UserId = record.UserId,
            SessionId = record.SessionId,
            Kind = Enum.TryParse<AiSessionKind>(record.Kind, out var kind) ? kind : AiSessionKind.Correction,
            Provider = Enum.TryParse<AiProvider>(record.Provider, out var provider) ? provider : AiProvider.Gemini,
            Model = Truncate(record.Model, 120),
            Status = Enum.TryParse<AiRequestStatus>(record.Status, out var status) ? status : AiRequestStatus.Failed,
            ErrorCode = Optional(record.ErrorCode, 60),
            LatencyMs = Math.Max(0, record.LatencyMs),
            InputTokens = record.InputTokens,
            OutputTokens = record.OutputTokens,
            ClientRequestId = Truncate(record.ClientRequestId, 64),
        };
        Requests.Add(row);
        // A failed audit row must never turn a successful AI answer into an error for the learner.
        try { await db.SaveChangesAsync(ct); }
        catch (Exception ex)
        {
            db.Entry(row).State = EntityState.Detached;
            logger.LogWarning(ex, "Could not record the AI request log for provider {Provider} model {Model}", row.Provider, row.Model);
        }
    }

    public Task<int> UsageTodayAsync(Guid userId, CancellationToken ct)
    {
        var since = DateTime.UtcNow.Date;
        return Requests.AsNoTracking().CountAsync(r => r.UserId == userId && r.Status == AiRequestStatus.Succeeded && r.CreatedAt >= since, ct);
    }

    public Task<bool> SeenRequestAsync(Guid userId, string clientRequestId, CancellationToken ct) =>
        string.IsNullOrWhiteSpace(clientRequestId)
            ? Task.FromResult(false)
            : Requests.AsNoTracking().AnyAsync(r => r.UserId == userId && r.ClientRequestId == clientRequestId, ct);

    private async Task<AiMessageView[]> MessageViewsAsync(Guid sessionId, CancellationToken ct)
    {
        // Every column of the row feeds the view, so there is nothing to project away here.
        var rows = await Messages.AsNoTracking().Where(m => m.SessionId == sessionId).OrderBy(m => m.SortOrder).ToArrayAsync(ct);
        return rows.Select(View).ToArray();
    }

    private static AiMessageView View(AiMessage m) =>
        new(m.Id, m.Role.ToString(), m.Content, m.StructuredJson, m.SortOrder, m.CreatedAt, m.Provider?.ToString(), m.Model);

    private static AiSessionView View(AiSession s) =>
        new(s.Id, s.Kind.ToString(), s.Topic, s.JlptLevel, s.LessonId, s.Voice, s.TurnCount, s.ClosedAt is null ? "Open" : "Closed",
            s.CreatedAt, s.UpdatedAt, s.ClosedAt, Feedback(s.FeedbackJson), s.Version);

    private static AiSessionFeedback? Feedback(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try { return JsonSerializer.Deserialize<AiSessionFeedback>(json, Serializer); }
        catch (JsonException) { return null; }
    }

    private static string Feedback(AiSessionFeedback feedback)
    {
        var json = JsonSerializer.Serialize(feedback, Serializer);
        if (json.Length <= 8000) return json;
        // Keep valid JSON rather than a truncated fragment the reader could not parse.
        return JsonSerializer.Serialize(new AiSessionFeedback(Truncate(feedback.SummaryVi, 1000), [], [], [], feedback.Score), Serializer);
    }

    // ---------- knowledge base ----------

    public async Task<CurriculumResult> SaveDocumentAsync(CurriculumActor actor, Guid? id, AiKnowledgeInput input,
        IReadOnlyList<AiChunkDraft> chunks, CancellationToken ct)
    {
        if (!Enum.TryParse<AiKnowledgeKind>(input.Kind, out var kind)) return new(Error: "validation_failed");
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var document = id.HasValue
            ? await Documents.SingleOrDefaultAsync(d => d.Id == id.Value, ct)
            : new AiKnowledgeDocument { CreatedBy = actor.Id };
        if (document is null) return Error("not_found");
        if (id.HasValue && document.Version != input.Version) return Error("conflict");
        if (document.ArchivedAt is not null) return Error("conflict");
        document.Title = Truncate(input.Title, 200);
        document.Source = Optional(input.Source, 300);
        document.Kind = kind;
        document.JlptLevel = Optional(input.JlptLevel, 2);
        document.LessonId = input.LessonId;
        document.UpdatedAt = DateTime.UtcNow;
        document.Version = Guid.NewGuid();
        if (!id.HasValue) Documents.Add(document);
        // Replace the chunks wholesale: ordinals and embeddings only make sense per body revision.
        else await Chunks.Where(c => c.DocumentId == document.Id).ExecuteDeleteAsync(ct);
        Chunks.AddRange(chunks.Select(c => new AiKnowledgeChunk
        {
            DocumentId = document.Id,
            Ordinal = c.Ordinal,
            Content = Truncate(c.Content, 4000),
            SearchText = Truncate(c.SearchText, 4000),
            TokenEstimate = c.TokenEstimate,
        }));
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException) { return Error("conflict"); }
        catch (DbUpdateException ex) when (Unique(ex)) { return Error("conflict"); }
        var view = await DocumentViewAsync(document, ct);
        await tx.CommitAsync(ct);
        return new(view);
    }

    public async Task<CurriculumResult> ListDocumentsAsync(CurriculumQuery query, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        var chunks = Chunks.AsNoTracking();
        var source = Documents.AsNoTracking();
        if (query.Kind is not null && Enum.TryParse<AiKnowledgeKind>(query.Kind, out var kind)) source = source.Where(d => d.Kind == kind);
        if (query.Query.Length > 0)
        {
            var text = query.Query.ToLowerInvariant();
            source = source.Where(d => d.Title.ToLower().Contains(text));
        }
        var total = await source.CountAsync(ct);
        var rows = await source.OrderByDescending(d => d.UpdatedAt).ThenBy(d => d.Id)
            .Skip((query.Page - 1) * query.PageSize).Take(query.PageSize)
            .Select(d => new
            {
                Document = d,
                Total = chunks.Count(c => c.DocumentId == d.Id),
                Embedded = chunks.Count(c => c.DocumentId == d.Id && c.Embedding != null),
            }).ToArrayAsync(ct);
        await tx.CommitAsync(ct);
        return new(new CurriculumPage<AiKnowledgeView>(rows.Select(r => View(r.Document, r.Total, r.Embedded)).ToArray(),
            query.Page, query.PageSize, total));
    }

    public async Task<CurriculumResult> ReadDocumentAsync(Guid id, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        var document = await Documents.AsNoTracking().SingleOrDefaultAsync(d => d.Id == id, ct);
        if (document is null) return Error("not_found");
        var chunks = await Chunks.AsNoTracking().Where(c => c.DocumentId == id).OrderBy(c => c.Ordinal)
            .Select(c => new AiKnowledgeChunkView(c.Id, c.Ordinal, c.Content, c.TokenEstimate, c.Embedding != null))
            .ToArrayAsync(ct);
        await tx.CommitAsync(ct);
        return new(new AiKnowledgeDetailView(View(document, chunks.Length, chunks.Count(c => c.Embedded)), chunks));
    }

    public async Task<CurriculumResult> TransitionDocumentAsync(CurriculumActor actor, Guid id, string action, Guid version, CancellationToken ct)
    {
        if (action is not ("publish" or "unpublish" or "archive")) return new(Error: "validation_failed");
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var document = await Documents.SingleOrDefaultAsync(d => d.Id == id, ct);
        if (document is null) return Error("not_found");
        if (document.Version != version) return Error("conflict");
        var now = DateTime.UtcNow;
        if (document.ArchivedAt is not null)
        {
            if (action != "archive") return Error("conflict");
            return new(await DocumentViewAsync(document, ct));
        }
        if (action == "publish" && document.Status == ContentStatus.Published || action == "unpublish" && document.Status == ContentStatus.Draft)
            return new(await DocumentViewAsync(document, ct));
        if (action == "archive") document.ArchivedAt = now;
        else document.Status = action == "publish" ? ContentStatus.Published : ContentStatus.Draft;
        document.UpdatedAt = now;
        document.Version = Guid.NewGuid();
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException) { return Error("conflict"); }
        var view = await DocumentViewAsync(document, ct);
        await tx.CommitAsync(ct);
        return new(view);
    }

    public async Task<CurriculumResult> SaveEmbeddingsAsync(Guid documentId, string model, IReadOnlyList<(Guid ChunkId, float[] Embedding)> embeddings, CancellationToken ct)
    {
        if (embeddings.Count == 0) return new(0);
        var map = new Dictionary<Guid, float[]>(embeddings.Count);
        foreach (var (chunkId, embedding) in embeddings) map[chunkId] = embedding;
        var ids = map.Keys.ToArray();
        var rows = await Chunks.Where(c => c.DocumentId == documentId && ids.Contains(c.Id)).ToArrayAsync(ct);
        if (rows.Length == 0) return new(0);
        var name = Optional(model, 120);
        foreach (var row in rows)
        {
            row.Embedding = map[row.Id];
            row.EmbeddingModel = name;
        }
        await db.SaveChangesAsync(ct);
        return new(rows.Length);
    }

    public Task<Guid[]> PendingEmbeddingChunksAsync(Guid documentId, CancellationToken ct) =>
        Chunks.AsNoTracking().Where(c => c.DocumentId == documentId && c.Embedding == null)
            .OrderBy(c => c.Ordinal).Select(c => c.Id).ToArrayAsync(ct);

    public async Task<AiRetrievedChunk[]> SearchAsync(AiRetrievalQuery query, float[]? embedding, CancellationToken ct)
    {
        var limit = Math.Clamp(query.Limit, 1, 20);
        var documents = Documents.AsNoTracking().Where(d => d.Status == ContentStatus.Published && d.ArchivedAt == null);
        if (!string.IsNullOrWhiteSpace(query.JlptLevel))
        {
            var level = query.JlptLevel.Trim();
            documents = documents.Where(d => d.JlptLevel == null || d.JlptLevel == level);
        }
        if (query.LessonId.HasValue)
        {
            var lessonId = query.LessonId.Value;
            documents = documents.Where(d => d.LessonId == null || d.LessonId == lessonId);
        }
        var chunks = Chunks.AsNoTracking();
        if (embedding is { Length: > 0 })
        {
            var candidates = await (from c in chunks
                                    join d in documents on c.DocumentId equals d.Id
                                    where c.Embedding != null
                                    orderby d.UpdatedAt descending, c.DocumentId, c.Ordinal
                                    select new { c.Id, c.DocumentId, c.Ordinal, c.Content, c.Embedding, d.Title, d.Source })
                .Take(CandidateChunks).ToArrayAsync(ct);
            return candidates
                .Select(c => new AiRetrievedChunk(c.DocumentId, c.Title, c.Source, c.Id, c.Ordinal, c.Content, Cosine(embedding, c.Embedding)))
                .Where(c => c.Score > 0).OrderByDescending(c => c.Score).ThenBy(c => c.Ordinal).Take(limit).ToArray();
        }
        var tokens = Tokens(query.Text);
        if (tokens.Length == 0) return [];
        // A LIKE prefilter on the first few tokens keeps the candidate set small; the score below
        // then uses every token of the question.
        var t0 = At(tokens, 0); var t1 = At(tokens, 1); var t2 = At(tokens, 2);
        var t3 = At(tokens, 3); var t4 = At(tokens, 4); var t5 = At(tokens, 5);
        var matches = await (from c in chunks
                             join d in documents on c.DocumentId equals d.Id
                             where t0 != null && c.SearchText.Contains(t0)
                                 || t1 != null && c.SearchText.Contains(t1)
                                 || t2 != null && c.SearchText.Contains(t2)
                                 || t3 != null && c.SearchText.Contains(t3)
                                 || t4 != null && c.SearchText.Contains(t4)
                                 || t5 != null && c.SearchText.Contains(t5)
                             orderby d.UpdatedAt descending, c.DocumentId, c.Ordinal
                             select new { c.Id, c.DocumentId, c.Ordinal, c.Content, c.SearchText, d.Title, d.Source })
            .Take(CandidateChunks).ToArrayAsync(ct);
        return matches
            .Select(c => new AiRetrievedChunk(c.DocumentId, c.Title, c.Source, c.Id, c.Ordinal, c.Content,
                tokens.Count(t => c.SearchText.Contains(t, StringComparison.Ordinal)) / (double)tokens.Length))
            .Where(c => c.Score > 0).OrderByDescending(c => c.Score).ThenBy(c => c.Ordinal).Take(limit).ToArray();
    }

    public Task<int> ChunkCountAsync(CancellationToken ct)
    {
        var published = Documents.AsNoTracking().Where(d => d.Status == ContentStatus.Published && d.ArchivedAt == null).Select(d => d.Id);
        return Chunks.AsNoTracking().CountAsync(c => published.Contains(c.DocumentId), ct);
    }

    private async Task<AiKnowledgeView> DocumentViewAsync(AiKnowledgeDocument document, CancellationToken ct)
    {
        var total = await Chunks.AsNoTracking().CountAsync(c => c.DocumentId == document.Id, ct);
        var embedded = await Chunks.AsNoTracking().CountAsync(c => c.DocumentId == document.Id && c.Embedding != null, ct);
        return View(document, total, embedded);
    }

    private static AiKnowledgeView View(AiKnowledgeDocument d, int chunks, int embedded) =>
        new(d.Id, d.Title, d.Source, d.Origin.ToString(), d.SourceUrl, d.Kind.ToString(), d.JlptLevel, d.LessonId,
            d.ArchivedAt is null ? d.Status.ToString() : "Archived", chunks, embedded, d.CreatedAt, d.UpdatedAt,
            d.FetchedAt, d.Version);

    public async Task<Guid?> FindByContentHashAsync(string contentHash, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(contentHash)) return null;
        return await Documents.AsNoTracking().Where(d => d.ContentHash == contentHash)
            .Select(d => (Guid?)d.Id).SingleOrDefaultAsync(ct);
    }

    // Ingestion create: provenance fields are set once here and never rewritten by manual edits,
    // so the original source survives later admin corrections. The filtered unique index on
    // content_hash is the dedupe arbiter when two imports race.
    public async Task<CurriculumResult> SaveImportedAsync(CurriculumActor actor, AiKnowledgeInput input, string origin,
        string? sourceUrl, string contentHash, IReadOnlyList<AiChunkDraft> chunks, CancellationToken ct)
    {
        if (!Enum.TryParse<AiKnowledgeOrigin>(origin, out var parsedOrigin)) return new(Error: "validation_failed");
        if (!Enum.TryParse<AiKnowledgeKind>(input.Kind, out var kind)) return new(Error: "validation_failed");
        if (await FindByContentHashAsync(contentHash, ct) is not null) return Error("duplicate");
        var document = new AiKnowledgeDocument
        {
            CreatedBy = actor.Id,
            Title = Truncate(input.Title, 200),
            Source = Optional(input.Source, 300),
            Origin = parsedOrigin,
            SourceUrl = Optional(sourceUrl, 1000),
            ContentHash = Optional(contentHash, 64),
            FetchedAt = DateTime.UtcNow,
            Kind = kind,
            JlptLevel = Optional(input.JlptLevel, 2),
            LessonId = input.LessonId,
            Status = ContentStatus.Draft,
        };
        Documents.Add(document);
        Chunks.AddRange(chunks.Select(c => new AiKnowledgeChunk
        {
            DocumentId = document.Id,
            Ordinal = c.Ordinal,
            Content = Truncate(c.Content, 4000),
            SearchText = Truncate(c.SearchText, 4000),
            TokenEstimate = c.TokenEstimate,
        }));
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException ex) when (Unique(ex))
        {
            db.Entry(document).State = EntityState.Detached;
            return Error("duplicate");
        }
        return new(await DocumentViewAsync(document, ct));
    }

    private static double Cosine(float[] query, float[]? candidate)
    {
        if (candidate is null || candidate.Length != query.Length || query.Length == 0) return 0;
        double dot = 0, left = 0, right = 0;
        for (var i = 0; i < query.Length; i++)
        {
            dot += (double)query[i] * candidate[i];
            left += (double)query[i] * query[i];
            right += (double)candidate[i] * candidate[i];
        }
        return left <= 0 || right <= 0 ? 0 : dot / (Math.Sqrt(left) * Math.Sqrt(right));
    }

    private static string? At(string[] tokens, int index) => index < tokens.Length ? tokens[index] : null;

    private static string[] Tokens(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return [];
        var tokens = new List<string>();
        var builder = new StringBuilder();
        foreach (var ch in text)
        {
            if (char.IsWhiteSpace(ch) || char.IsSeparator(ch) || char.IsPunctuation(ch) || char.IsSymbol(ch)) { Flush(tokens, builder); continue; }
            builder.Append(char.ToLowerInvariant(ch));
        }
        Flush(tokens, builder);
        return tokens.Distinct(StringComparer.Ordinal).Take(QueryTokens).ToArray();
    }

    private static void Flush(List<string> tokens, StringBuilder builder)
    {
        if (builder.Length == 0) return;
        var token = builder.ToString();
        builder.Clear();
        // One Latin letter is noise, but one CJK character is a real query.
        if (token.Length >= 2 || Cjk(token[0])) tokens.Add(token);
    }

    private static bool Cjk(char ch) => ch is >= '\u3000' and <= '\u9fff' or >= '\uf900' and <= '\ufaff' or >= '\uff66' and <= '\uff9d';

    // ---------- lesson context ----------

    public async Task<AiLessonSnapshot?> LessonSnapshotAsync(Guid lessonId, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        var lesson = await (from l in db.Lessons.AsNoTracking()
                            join c in db.Courses.AsNoTracking() on l.CourseId equals c.Id
                            where l.Id == lessonId && l.Status == ContentStatus.Published && l.ArchivedAt == null
                                && c.Status == ContentStatus.Published && c.ArchivedAt == null
                            select new { Lesson = l.Title, Course = c.Title, c.JlptLevel }).SingleOrDefaultAsync(ct);
        if (lesson is null) return null;
        var vocabulary = await (from link in db.LessonVocabulary.AsNoTracking()
                                join v in db.VocabularyEntries.AsNoTracking() on link.VocabularyId equals v.Id
                                where link.LessonId == lessonId && v.ArchivedAt == null
                                orderby link.SortOrder, v.Surface
                                select v.Surface + "(" + v.Reading + ") = " + v.MeaningVi).Take(VocabularyLines).ToArrayAsync(ct);
        var grammar = await db.GrammarPoints.AsNoTracking().Where(g => g.LessonId == lessonId)
            .OrderBy(g => g.SortOrder).ThenBy(g => g.Title)
            .Select(g => g.Title + ": " + g.Pattern).Take(GrammarLines).ToArrayAsync(ct);
        await tx.CommitAsync(ct);
        return new(lessonId, lesson.Course, lesson.Lesson, lesson.JlptLevel, vocabulary, grammar);
    }

    // ---------- shared ----------

    private static bool Unique(DbUpdateException ex) => ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation };

    private static string Truncate(string? value, int max) => value is null ? "" : value.Length <= max ? value : value[..max];

    private static string? Optional(string? value, int max) => string.IsNullOrWhiteSpace(value) ? null : Truncate(value.Trim(), max);

    private static CurriculumResult Error(string code) => new(Error: $"ai.{code}");
}
