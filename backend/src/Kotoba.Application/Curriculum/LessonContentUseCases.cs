namespace Kotoba.Application.Curriculum;

public sealed class LessonContentUseCases(ILessonContentStore store)
{
    public Task<CurriculumResult> ListAsync(CurriculumQuery q, CancellationToken ct)
        => q.Page is >= 1 and <= 100000 && q.PageSize is >= 1 and <= 100 && q.Query.Length <= 100
            ? store.VocabularyListAsync(q with { Query = q.Query.Trim() }, ct) : Invalid("query", "Invalid search or pagination.");
    public Task<CurriculumResult> VocabularyAsync(Guid id, bool editorial, CancellationToken ct) => store.VocabularyAsync(id, editorial, ct);
    public Task<CurriculumResult> ContentAsync(Guid id, bool editorial, CancellationToken ct) => store.ContentAsync(id, editorial, ct);

    public Task<CurriculumResult> SaveVocabularyAsync(CurriculumActor actor, Guid? id, VocabularyInput input, CancellationToken ct)
    {
        input = input with { Surface = Clean(input.Surface), Reading = Clean(input.Reading), MeaningVi = Clean(input.MeaningVi),
            PartOfSpeech = Clean(input.PartOfSpeech), JlptLevel = Clean(input.JlptLevel)?.ToUpperInvariant(), UsageNote = Clean(input.UsageNote) };
        var errors = new Dictionary<string, string[]>();
        Text(errors, "surface", input.Surface, 120); Text(errors, "reading", input.Reading, 200);
        Text(errors, "meaningVi", input.MeaningVi, 4000); Text(errors, "partOfSpeech", input.PartOfSpeech, 40);
        if (!Kotoba.Domain.Curriculum.JlptLevels.IsSupported(input.JlptLevel)) errors["jlptLevel"] = ["Choose a JLPT level from N5 to N1."];
        if (input.UsageNote?.Length > 4000) errors["usageNote"] = ["Maximum 4000 characters."];
        if (id.HasValue && !Version(input.Version)) errors["version"] = ["Version is required."];
        Examples(errors, input.Examples);
        return errors.Count > 0 ? Invalid(errors) : store.SaveVocabularyAsync(actor, id, input, ct);
    }

    public Task<CurriculumResult> LinkAsync(CurriculumActor actor, Guid lessonId, VocabularyLinksInput input, CancellationToken ct)
    {
        if (!Version(input.Version)) return Invalid("version", "Version is required.");
        if (input.Items is null || input.Items.Length > 300 || input.Items.Any(x => x is null || x.VocabularyId == Guid.Empty
            || x.SortOrder is < 0 or > 1000000 || x.Category?.Length > 80)
            || input.Items.Select(x => x.VocabularyId).Distinct().Count() != input.Items.Length
            || input.Items.Select(x => x.SortOrder).Distinct().Count() != input.Items.Length)
            return Invalid("items", "Use up to 300 distinct entries with distinct sort orders and category up to 80 characters.");
        return store.LinkVocabularyAsync(actor, lessonId, input with { Items = input.Items.Select(x => x with { Category = Clean(x.Category) }).ToArray() }, ct);
    }

    public Task<CurriculumResult> GrammarAsync(CurriculumActor actor, Guid? id, Guid? lessonId, GrammarInput input, CancellationToken ct)
    {
        input = input with { Title = Clean(input.Title), Pattern = Clean(input.Pattern), ExplanationVi = Clean(input.ExplanationVi) };
        var errors = new Dictionary<string, string[]>();
        if (!Version(input.Version)) errors["version"] = ["Lesson version is required."];
        Text(errors, "title", input.Title, 200); Text(errors, "pattern", input.Pattern, 2000); Text(errors, "explanationVi", input.ExplanationVi, 12000);
        if (input.SortOrder is not (>= 0 and <= 1000000)) errors["sortOrder"] = ["Invalid order."];
        Examples(errors, input.Examples);
        return errors.Count > 0 ? Invalid(errors) : store.SaveGrammarAsync(actor, id, lessonId, input, ct);
    }

    public Task<CurriculumResult> RemoveGrammarAsync(CurriculumActor actor, Guid id, VersionInput input, CancellationToken ct)
        => Version(input.Version) ? store.RemoveGrammarAsync(actor, id, input.Version!.Value, ct) : Invalid("version", "Lesson version is required.");

    public static bool ValidExample(ExampleInput example)
    {
        var errors = new Dictionary<string, string[]>(); Examples(errors, [example]); return errors.Count == 0;
    }
    private static void Examples(Dictionary<string, string[]> errors, ExampleInput[]? examples)
    {
        if (examples is null || examples.Length > 20 || examples.Any(x => x is null)) { errors["examples"] = ["Provide up to 20 examples."]; return; }
        if (examples.Select(x => x.SortOrder).Distinct().Count() != examples.Length) errors["examples"] = ["Example orders must be distinct."];
        for (var i = 0; i < examples.Length; i++)
        {
            var e = examples[i]; var field = $"examples[{i}]";
            Text(errors, field + ".sentenceJa", e.SentenceJa, 2000); Text(errors, field + ".reading", e.Reading, 2000); Text(errors, field + ".translationVi", e.TranslationVi, 2000);
            if (e.SortOrder is not (>= 0 and <= 1000000)) errors[field + ".sortOrder"] = ["Invalid order."];
            var segments = e.Segments ?? [];
            if (segments.Length > 200 || segments.Any(s => s is null || string.IsNullOrEmpty(s.Text) || s.Text.Length > 2000 || s.Reading is { Length: > 2000 } || s.VocabularyId == Guid.Empty))
                errors[field + ".segments"] = ["Invalid segments."];
            else if (segments.Length > 0 && string.Concat(segments.Select(s => s.Text)) != e.SentenceJa)
                errors[field + ".segments"] = ["Segments must reproduce the original sentence exactly."];
            if (segments.Any(s => s is not null && s.Reading is not null && string.IsNullOrWhiteSpace(s.Reading)))
                errors[field + ".segments"] = ["Use null for segments without furigana."];
        }
    }
    private static bool Version(Guid? value) => value.HasValue && value != Guid.Empty;
    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    private static void Text(Dictionary<string, string[]> errors, string field, string? value, int max)
    { if (string.IsNullOrWhiteSpace(value) || value.Length > max) errors[field] = [$"Required, maximum {max} characters."]; }
    private static Task<CurriculumResult> Invalid(string field, string message) => Invalid(new Dictionary<string, string[]> { [field] = [message] });
    private static Task<CurriculumResult> Invalid(Dictionary<string, string[]> errors) => Task.FromResult(new CurriculumResult(Error: "validation_failed", Errors: errors));
}
