using Kotoba.Application.Curriculum;
using Kotoba.Domain.Ai;

namespace Kotoba.Application.Ai;

// Multi-turn conversation and kaiwa. Kaiwa is the same pipeline with Voice = true: the browser does
// speech-to-text and text-to-speech, so only the transcript ever reaches this layer.
public sealed class AiConversationUseCases(AiGateway gateway, IAiSessionStore sessions, IAiLessonContext lessons)
{
    public async Task<CurriculumResult> StartAsync(CurriculumActor actor, AiSessionInput input, CancellationToken ct)
    {
        // Correction and LessonQa sessions are created by the tutor use cases, never started by the learner.
        var kind = input.Kind is "Conversation" or "Kaiwa" ? input.Kind : null;
        var topic = AiText.Clean(input.Topic);
        var level = AiText.Level(input.JlptLevel);
        var errors = new Dictionary<string, string[]>();
        if (kind is null) errors["kind"] = ["Choose Conversation or Kaiwa."];
        if (input.Topic is not null && topic is not { Length: >= 1 and <= 120 }) errors["topic"] = ["Topic must contain 1–120 characters."];
        if (input.JlptLevel is not null && level is null) errors["jlptLevel"] = ["Choose a level from N5 to N1."];
        if (errors.Count > 0) return AiText.Invalid(errors);

        var lessonId = input.LessonId is { } value && value != Guid.Empty ? value : (Guid?)null;
        if (lessonId is not null && await lessons.LessonSnapshotAsync(lessonId.Value, ct) is null)
            return AiText.Fail("curriculum.not_found");
        return await sessions.CreateSessionAsync(actor,
            new AiSessionInput(kind, topic, level, lessonId, input.Voice || kind is "Kaiwa"), ct);
    }

    public Task<CurriculumResult> ListAsync(CurriculumActor actor, CurriculumQuery query, CancellationToken ct)
        => query.Page is < 1 or > 100000 || query.PageSize is < 1 or > 100 || query.Query.Length > 100
            ? Task.FromResult(AiText.Invalid("query", "Invalid pagination or search."))
            : sessions.ListSessionsAsync(actor, query with { Query = query.Query.Trim() }, ct);

    public Task<CurriculumResult> ReadAsync(CurriculumActor actor, Guid id, CancellationToken ct)
        => id == Guid.Empty ? Task.FromResult(AiText.Fail("ai.not_found")) : sessions.ReadSessionAsync(actor, id, ct);

    public async Task<CurriculumResult> TurnAsync(CurriculumActor actor, Guid id, AiTurnInput input, CancellationToken ct)
    {
        if (id == Guid.Empty) return AiText.Fail("ai.not_found");
        var requestId = AiText.Clean(input.ClientRequestId);
        var text = AiText.Clean(input.Text);
        var errors = new Dictionary<string, string[]>();
        if (text is not { Length: >= 1 and <= 600 }) errors["text"] = ["Write 1–600 characters."];
        if (!AiText.RequestId(requestId)) errors["clientRequestId"] = ["Provide a request id of 8–64 letters, digits, hyphens or underscores."];
        if (input.TranscriptConfidence is { } confidence && (double.IsNaN(confidence) || confidence < 0 || confidence > 1))
            errors["transcriptConfidence"] = ["Confidence must be between 0 and 1."];
        if (errors.Count > 0) return AiText.Invalid(errors);
        var body = text!;

        var context = await sessions.SessionContextAsync(actor.Id, id, Math.Clamp(gateway.Options.HistoryTurns, 1, 50), ct);
        if (context is null) return AiText.Fail("ai.not_found");
        var (session, history) = context.Value;
        if (Closed(session)) return AiText.Fail("ai.session_closed");
        if (session.TurnCount >= gateway.Options.SessionTurnLimit) return AiText.Fail("ai.limit_reached");
        // Typed practice must be Japanese; a speech transcript may legitimately be garbled, so any script is accepted.
        if (!session.Voice && !AiText.HasJapanese(body)) return AiText.Invalid("text", "Write your message in Japanese.");

        var messages = new List<AiPromptMessage>
        {
            new("system", AiPrompts.Turn(AiText.Level(session.JlptLevel), session.Topic, session.Voice)),
        };
        if (session.LessonId is { } lessonId && lessonId != Guid.Empty)
        {
            var snapshot = await lessons.LessonSnapshotAsync(lessonId, ct);
            if (snapshot is not null) messages.Add(new AiPromptMessage("system", AiPrompts.TurnLessonHint(Bounded(snapshot))));
        }
        messages.AddRange(History(history, gateway.Options.HistoryTurns));
        messages.Add(new AiPromptMessage("user", AiPrompts.TurnUser(body, session.Voice, input.TranscriptConfidence)));

        var prompt = new AiPrompt(messages, true, gateway.Options.MaxOutputTokens, 0.6);
        var run = await gateway.RunAsync(actor, Kind(session.Kind), id, requestId, input.KeyId, prompt, ParseTurn, ct);
        var payload = run.Value;
        if (payload is null) return AiText.Fail(run.Error ?? "ai.invalid_output");

        var coaching = new AiTurnCoaching(payload.CorrectedJa, payload.Reading, payload.ExplanationVi, payload.Suggestions);
        var structured = AiJson.Write(coaching, 12000);
        // Both turns are written in one call so a provider failure can never leave half a turn behind.
        var appended = await sessions.AppendTurnAsync(actor, id, body, payload.Reply, structured,
            run.Provider, run.Model, run.LatencyMs, ct);
        if (appended.Error is not null) return appended;
        return new CurriculumResult(Turn(appended.Value, session, body, payload.Reply, structured, coaching, run));
    }

    public async Task<CurriculumResult> CloseAsync(CurriculumActor actor, Guid id, CancellationToken ct)
    {
        if (id == Guid.Empty) return AiText.Fail("ai.not_found");
        var depth = Math.Clamp(Math.Max(gateway.Options.HistoryTurns, gateway.Options.SessionTurnLimit), 1, 100);
        var context = await sessions.SessionContextAsync(actor.Id, id, depth, ct);
        if (context is null) return AiText.Fail("ai.not_found");
        var (session, history) = context.Value;
        // Closing an already closed session returns the stored report instead of paying for a second one.
        if (Closed(session)) return new CurriculumResult(session);
        if (session.TurnCount <= 0 || history.Length == 0)
            return await sessions.CloseSessionAsync(actor, id, new AiSessionFeedback("", [], [], [], null), ct);

        var messages = new List<AiPromptMessage>
        {
            new("system", AiPrompts.Feedback(AiText.Level(session.JlptLevel), session.Topic, session.Voice)),
        };
        messages.AddRange(History(history, depth));
        messages.Add(new AiPromptMessage("user", AiPrompts.FeedbackUser));

        var prompt = new AiPrompt(messages, true, gateway.Options.MaxOutputTokens, 0.3);
        var run = await gateway.RunAsync(actor, Kind(session.Kind), id, "close-" + Guid.NewGuid().ToString("N"),
            null, prompt, ParseFeedback, ct);
        var feedback = run.Value;
        if (feedback is null) return AiText.Fail(run.Error ?? "ai.invalid_output");
        return await sessions.CloseSessionAsync(actor, id, feedback, ct);
    }

    private static bool Closed(AiSessionView session)
        => session.ClosedAt is not null || string.Equals(session.Status, "Closed", StringComparison.OrdinalIgnoreCase);

    private static AiSessionKind Kind(string? kind) => kind is "Kaiwa" ? AiSessionKind.Kaiwa : AiSessionKind.Conversation;

    private static AiLessonSnapshot Bounded(AiLessonSnapshot snapshot) => snapshot with
    {
        Vocabulary = AiText.Lines(snapshot.Vocabulary, AiPrompts.MaxVocabularyLines, 300),
        Grammar = AiText.Lines(snapshot.Grammar, AiPrompts.MaxGrammarLines, 600),
    };

    private static List<AiPromptMessage> History(AiPromptMessage[]? history, int maxTurns)
    {
        var kept = new List<AiPromptMessage>();
        if (history is null) return kept;
        var cap = Math.Clamp(maxTurns, 1, 100) * 2;
        foreach (var message in history.Where(m => m is not null).TakeLast(cap))
        {
            var role = message.Role is "user" or "assistant" or "system" ? message.Role : "user";
            var content = AiText.Limit(message.Content, AiPrompts.MaxHistoryChars);
            if (content is not null) kept.Add(new AiPromptMessage(role, content));
        }
        return kept;
    }

    // The store owns the persisted message rows; whatever shape it hands back, the learner gets one complete turn.
    private AiTurnView Turn(object? value, AiSessionView session, string userText, string assistantText,
        string? structured, AiTurnCoaching coaching, AiGatewayResult<TurnPayload> run)
    {
        var limit = gateway.Options.SessionTurnLimit;
        switch (value)
        {
            case AiTurnView view:
                return view with { Coaching = view.Coaching ?? coaching, TurnLimit = limit };
            case AiSessionDetailView detail when detail.Messages.Length >= 2:
                return new AiTurnView(detail.Messages[^2], detail.Messages[^1], coaching, detail.Session.TurnCount, limit);
            case AiMessageView[] { Length: >= 2 } rows:
                return new AiTurnView(rows[^2], rows[^1], coaching, session.TurnCount + 1, limit);
            default:
                var order = session.TurnCount * 2;
                var now = DateTime.UtcNow;
                return new AiTurnView(
                    new AiMessageView(Guid.NewGuid(), "User", userText, null, order, now, null, null),
                    new AiMessageView(Guid.NewGuid(), "Assistant", assistantText, structured, order + 1, now, run.Provider, run.Model),
                    coaching, session.TurnCount + 1, limit);
        }
    }

    private static TurnPayload? ParseTurn(string text)
    {
        var dto = AiJson.Parse<TurnDto>(text);
        if (dto is null) return null;
        var reply = AiText.Limit(dto.Reply, 2000);
        if (reply is null) return null;
        var corrected = AiText.Limit(dto.CorrectedJa, 1200);
        return new TurnPayload(reply, corrected, corrected is null ? null : AiText.Limit(dto.Reading, 1200),
            AiText.Limit(dto.ExplanationVi, 2000) ?? "", AiText.Lines(dto.Suggestions, 4, 200));
    }

    private static AiSessionFeedback? ParseFeedback(string text)
    {
        var dto = AiJson.Parse<FeedbackDto>(text);
        if (dto is null) return null;
        var summary = AiText.Limit(dto.SummaryVi, 2000);
        if (summary is null) return null;
        // Score is a rough JLPT-relative impression, never an official score; anything outside 0..100 is dropped.
        var score = dto.Score is >= 0 and <= 100 ? dto.Score : null;
        return new AiSessionFeedback(summary, AiText.Lines(dto.Strengths, 5, 300), AiText.Lines(dto.Improvements, 5, 300),
            AiText.Lines(dto.Vocabulary, 10, 120), score);
    }

    private sealed record TurnPayload(string Reply, string? CorrectedJa, string? Reading, string ExplanationVi, string[] Suggestions);
    private sealed record TurnDto(string? Reply, string? CorrectedJa, string? Reading, string? ExplanationVi, string[]? Suggestions);
    private sealed record FeedbackDto(string? SummaryVi, string[]? Strengths, string[]? Improvements, string[]? Vocabulary, int? Score);
}
