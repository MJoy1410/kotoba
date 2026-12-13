using Kotoba.Application.Curriculum;
using Kotoba.Domain.Ai;

namespace Kotoba.Application.Ai;

// Sentence correction and lesson Q&A. Both go through AiGateway and never render raw model text as structured data.
public sealed class AiTutorUseCases(AiGateway gateway, IAiLessonContext lessons, AiKnowledgeUseCases knowledge)
{
    public async Task<CurriculumResult> CorrectAsync(CurriculumActor actor, AiCorrectionInput input, CancellationToken ct)
    {
        var sentence = AiText.Clean(input.SentenceJa);
        var level = AiText.Level(input.JlptLevel);
        var requestId = AiText.Clean(input.ClientRequestId);
        var errors = new Dictionary<string, string[]>();
        if (sentence is not { Length: >= 1 and <= 600 } || !AiText.HasJapanese(sentence))
            errors["sentenceJa"] = ["Write 1–600 characters containing Japanese script."];
        if (input.JlptLevel is not null && level is null) errors["jlptLevel"] = ["Choose a level from N5 to N1."];
        if (!AiText.RequestId(requestId)) errors["clientRequestId"] = ["Provide a request id of 8–64 letters, digits, hyphens or underscores."];
        if (errors.Count > 0) return AiText.Invalid(errors);
        var original = sentence!;

        var messages = new List<AiPromptMessage> { new("system", AiPrompts.Correction(level)) };
        var snapshot = input.LessonId is { } lessonId && lessonId != Guid.Empty
            ? await lessons.LessonSnapshotAsync(lessonId, ct) : null;
        // A missing or unpublished lesson only costs the extra hint; the correction itself still works.
        if (snapshot is not null) messages.Add(new AiPromptMessage("system", AiPrompts.CorrectionLessonHint(Bounded(snapshot))));
        messages.Add(new AiPromptMessage("user", AiPrompts.CorrectionUser(original)));

        var prompt = new AiPrompt(messages, true, gateway.Options.MaxOutputTokens, 0.2);
        var run = await gateway.RunAsync(actor, AiSessionKind.Correction, null, requestId, input.KeyId, prompt, ParseCorrection, ct);
        var payload = run.Value;
        if (payload is null) return AiText.Fail(run.Error ?? "ai.invalid_output");

        var corrected = string.IsNullOrWhiteSpace(payload.Corrected) ? original : payload.Corrected;
        var already = payload.AlreadyCorrect || string.Equals(corrected, original, StringComparison.Ordinal);
        var notes = already ? Array.Empty<AiCorrectionNote>() : payload.Notes;
        return new CurriculumResult(new AiCorrectionView(Guid.NewGuid(), original, corrected, already,
            notes, payload.ExplanationVi, run.Provider, run.Model, DateTime.UtcNow));
    }

    public async Task<CurriculumResult> LessonQaAsync(CurriculumActor actor, Guid lessonId, AiLessonQaInput input, CancellationToken ct)
    {
        var question = AiText.Clean(input.Question);
        var requestId = AiText.Clean(input.ClientRequestId);
        var errors = new Dictionary<string, string[]>();
        if (question is not { Length: >= 1 and <= 500 }) errors["question"] = ["Ask a question of 1–500 characters."];
        if (!AiText.RequestId(requestId)) errors["clientRequestId"] = ["Provide a request id of 8–64 letters, digits, hyphens or underscores."];
        if (errors.Count > 0) return AiText.Invalid(errors);
        if (lessonId == Guid.Empty) return AiText.Fail("curriculum.not_found");
        var asked = question!;

        var snapshot = await lessons.LessonSnapshotAsync(lessonId, ct);
        if (snapshot is null) return AiText.Fail("curriculum.not_found");
        var vocabulary = AiText.Lines(snapshot.Vocabulary, AiPrompts.MaxVocabularyLines, 300);
        var grammar = AiText.Lines(snapshot.Grammar, AiPrompts.MaxGrammarLines, 600);

        // The knowledge base is empty today: retrieval returns an empty array and the answer comes from the lesson alone.
        var retrieved = await knowledge.RetrieveAsync(actor.Id,
            new AiRetrievalQuery(asked, snapshot.JlptLevel, lessonId, AiPrompts.MaxKnowledgeChunks), input.KeyId, ct);
        var used = retrieved.Where(c => !string.IsNullOrWhiteSpace(c.Content)).Take(AiPrompts.MaxKnowledgeChunks).ToArray();
        var excerpts = used.Select(c => AiText.Limit(c.Content, AiPrompts.MaxChunkChars) ?? "").ToArray();

        var prompt = new AiPrompt([
            new AiPromptMessage("system", AiPrompts.LessonQa(AiText.Level(snapshot.JlptLevel))),
            new AiPromptMessage("user", AiPrompts.LessonQaUser(snapshot, vocabulary, grammar, excerpts, asked)),
        ], true, gateway.Options.MaxOutputTokens, 0.2);
        var run = await gateway.RunAsync(actor, AiSessionKind.LessonQa, null, requestId, input.KeyId, prompt, ParseLessonQa, ct);
        var answer = run.Value;
        if (answer is null) return AiText.Fail(run.Error ?? "ai.invalid_output");

        // Citations describe exactly what went into the prompt; nothing here is invented by the model.
        var lesson = new List<AiCitation>
        {
            new("Lesson", Label(snapshot.LessonTitle, 200),
                AiText.Limit($"{snapshot.CourseTitle} / {snapshot.LessonTitle} ({snapshot.JlptLevel})", 300) ?? "", null),
        };
        if (vocabulary.Length > 0)
            lesson.Add(new AiCitation("Vocabulary", Label(snapshot.LessonTitle, 200),
                AiText.Limit(string.Join(" / ", vocabulary), 700) ?? "", null));
        lesson.AddRange(grammar.Select(line => new AiCitation("Grammar", Label(line, 120), AiText.Limit(line, 300) ?? "", null)));
        var citations = used.Select(c => new AiCitation("Knowledge", Label(c.DocumentTitle, 200),
            AiText.Limit(c.Content, AiPrompts.MaxChunkChars) ?? "", c.DocumentId)).ToArray();

        return new CurriculumResult(new AiLessonQaView(Guid.NewGuid(), asked, answer.AnswerVi, [.. lesson], citations,
            answer.Extra, run.Provider, run.Model, DateTime.UtcNow));
    }

    private static AiLessonSnapshot Bounded(AiLessonSnapshot snapshot) => snapshot with
    {
        Vocabulary = AiText.Lines(snapshot.Vocabulary, AiPrompts.MaxVocabularyLines, 300),
        Grammar = AiText.Lines(snapshot.Grammar, AiPrompts.MaxGrammarLines, 600),
    };

    private static string Label(string? value, int max) => AiText.Limit(value, max) ?? "";

    private static CorrectionPayload? ParseCorrection(string text)
    {
        var dto = AiJson.Parse<CorrectionDto>(text);
        if (dto is null) return null;
        var already = dto.AlreadyCorrect ?? false;
        var corrected = AiText.Limit(dto.Corrected, 1200);
        var explanation = AiText.Limit(dto.ExplanationVi, 4000);
        if (explanation is null || (corrected is null && !already)) return null;
        var notes = (dto.Notes ?? [])
            .Where(n => n is not null && !string.IsNullOrWhiteSpace(n.Issue) && !string.IsNullOrWhiteSpace(n.Fix))
            .Take(5)
            .Select(n => new AiCorrectionNote(AiText.Limit(n.Issue, 400) ?? "", AiText.Limit(n.Fix, 400) ?? "",
                AiText.Limit(n.Grammar, 200)))
            .ToArray();
        return new CorrectionPayload(corrected ?? "", already, explanation, notes);
    }

    private static LessonQaPayload? ParseLessonQa(string text)
    {
        var dto = AiJson.Parse<LessonQaDto>(text);
        var answer = AiText.Limit(dto?.AnswerVi, 6000);
        return answer is null ? null : new LessonQaPayload(answer, AiText.Limit(dto?.Extra, 6000) ?? "");
    }

    private sealed record CorrectionPayload(string Corrected, bool AlreadyCorrect, string ExplanationVi, AiCorrectionNote[] Notes);
    private sealed record LessonQaPayload(string AnswerVi, string Extra);
    private sealed record CorrectionDto(string? Corrected, bool? AlreadyCorrect, string? ExplanationVi, CorrectionNoteDto[]? Notes);
    private sealed record CorrectionNoteDto(string? Issue, string? Fix, string? Grammar);
    private sealed record LessonQaDto(string? AnswerVi, string? Extra, bool? UsedContext);
}
