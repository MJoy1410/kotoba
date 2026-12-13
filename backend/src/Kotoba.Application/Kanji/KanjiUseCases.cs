using System.Text;
using System.Text.RegularExpressions;
using Kotoba.Application.Curriculum;

namespace Kotoba.Application.Kanji;

public sealed partial class KanjiUseCases(IKanjiStore store)
{
    public Task<CurriculumResult> ListAsync(CurriculumQuery q, CancellationToken ct) => Valid(q) ? store.KanjiListAsync(Normalize(q), ct) : Invalid("query");
    public Task<CurriculumResult> CharacterAsync(Guid id, bool editorial, CancellationToken ct) => store.KanjiAsync(id, editorial, ct);
    public Task<CurriculumResult> LessonsAsync(Guid id, CurriculumQuery q, bool editorial, CancellationToken ct)
        => Valid(q) ? store.KanjiLessonsAsync(id, Normalize(q), editorial, ct) : Invalid("query");
    public Task<CurriculumResult> LessonAsync(Guid id, bool editorial, CancellationToken ct) => store.KanjiLessonAsync(id, editorial, ct);
    public Task<CurriculumResult> VocabularyAsync(Guid id, bool editorial, CancellationToken ct) => store.VocabularyKanjiAsync(id, editorial, ct);
    public Task<CurriculumResult> WordsAsync(Guid id, CurriculumQuery q, bool editorial, CancellationToken ct)
        => Valid(q) ? store.KanjiVocabularyAsync(id, Normalize(q), editorial, ct) : Invalid("query");

    public Task<CurriculumResult> SaveAsync(CurriculumActor actor, Guid? id, KanjiInput input, CancellationToken ct)
    {
        input = input with { Character = input.Character?.Trim().Normalize(NormalizationForm.FormC), HanViet = input.HanViet?.Trim(),
            MeaningVi = input.MeaningVi?.Trim(), Mnemonic = Clean(input.Mnemonic), JlptLevel = input.JlptLevel?.Trim().ToUpperInvariant(),
            OnReadings = input.OnReadings?.Select(s => s?.Trim() ?? "").ToArray(), KunReadings = input.KunReadings?.Select(s => s?.Trim() ?? "").ToArray() };
        if (!IsKanji(input.Character)) return Invalid("character");
        if (!Text(input.HanViet, 100)) return Invalid("hanViet");
        if (!Text(input.MeaningVi, 4000)) return Invalid("meaningVi");
        if (!Readings(input.OnReadings) || !Readings(input.KunReadings)) return Invalid("readings");
        if (input.StrokeCount is not (null or >= 1 and <= 64)) return Invalid("strokeCount");
        if (input.Mnemonic?.Length > 4000) return Invalid("mnemonic");
        if (!Kotoba.Domain.Curriculum.JlptLevels.IsSupported(input.JlptLevel)) return Invalid("jlptLevel");
        if (id.HasValue && !Version(input.Version)) return Invalid("version");
        return store.SaveKanjiAsync(actor, id, input, ct);
    }

    public Task<CurriculumResult> SaveLessonAsync(CurriculumActor actor, Guid? id, Guid? courseId, KanjiLessonInput input, CancellationToken ct)
    {
        input = input with { Slug = input.Slug?.Trim().ToLowerInvariant(), Title = input.Title?.Trim(), Description = Clean(input.Description) };
        if (!Text(input.Slug, 100) || !Slug().IsMatch(input.Slug!)) return Invalid("slug");
        if (!Text(input.Title, 200)) return Invalid("title");
        if (input.Description?.Length > 4000) return Invalid("description");
        if (input.SortOrder is not (>= 0 and <= 1000000)) return Invalid("sortOrder");
        if (id.HasValue && !Version(input.Version)) return Invalid("version");
        return store.SaveKanjiLessonAsync(actor, id, courseId, input, ct);
    }

    public Task<CurriculumResult> ItemsAsync(CurriculumActor actor, Guid id, KanjiItemsInput input, CancellationToken ct)
    {
        if (!Version(input.Version)) return Invalid("version");
        if (input.Items is not { Length: <= 200 } || input.Items.Any(i => i is null || i.KanjiId == Guid.Empty || i.SortOrder is < 0 or > 1000000)
            || input.Items.Select(i => i.KanjiId).Distinct().Count() != input.Items.Length
            || input.Items.Select(i => i.SortOrder).Distinct().Count() != input.Items.Length) return Invalid("items");
        return store.KanjiItemsAsync(actor, id, input, ct);
    }

    public Task<CurriculumResult> ContentAsync(CurriculumActor actor, Guid id, KanjiContentInput input, CancellationToken ct)
    {
        if (!Version(input.Version)) return Invalid("version");
        if (input.Groups is not { Length: <= 200 } || input.Groups.Any(g => g is null || g.KanjiId == Guid.Empty)
            || input.Groups.Select(g => g.KanjiId).Distinct().Count() != input.Groups.Length) return Invalid("groups");
        foreach (var g in input.Groups)
        {
            if (g.Vocabulary is not { Length: <= 30 } || g.Vocabulary.Any(v => v is null || v.VocabularyId == Guid.Empty || v.SortOrder is < 0 or > 1000000 || v.Category?.Length > 80)
                || g.Vocabulary.Select(v => v.VocabularyId).Distinct().Count() != g.Vocabulary.Length
                || g.Vocabulary.Select(v => v.SortOrder).Distinct().Count() != g.Vocabulary.Length) return Invalid("vocabulary");
            if (g.Examples is not { Length: <= 20 } || g.Examples.Any(e => e is null || string.IsNullOrWhiteSpace(e.SentenceJa) || e.SentenceJa.Length > 2000
                || string.IsNullOrWhiteSpace(e.Reading) || e.Reading.Length > 2000 || string.IsNullOrWhiteSpace(e.TranslationVi) || e.TranslationVi.Length > 2000
                || e.SortOrder is < 0 or > 1000000) || g.Examples.Select(e => e.SortOrder).Distinct().Count() != g.Examples.Length) return Invalid("examples");
        }
        if (input.Groups.Sum(g => g.Vocabulary!.Length) > 500 || input.Groups.Sum(g => g.Examples!.Length) > 200) return Invalid("groups");
        input = input with { Groups = input.Groups.Select(g => g with { Vocabulary = g.Vocabulary!.Select(v => v with { Category = Clean(v.Category) }).ToArray() }).ToArray() };
        return store.SaveKanjiContentAsync(actor, id, input, ct);
    }

    public Task<CurriculumResult> LinkAsync(CurriculumActor actor, Guid id, VocabularyKanjiInput input, CancellationToken ct)
    {
        if (!Version(input.Version)) return Invalid("version");
        if (input.KanjiIds is not { Length: <= 120 } || input.KanjiIds.Contains(Guid.Empty) || input.KanjiIds.Distinct().Count() != input.KanjiIds.Length) return Invalid("kanjiIds");
        return store.LinkKanjiAsync(actor, id, input, ct);
    }
    public Task<CurriculumResult> TransitionAsync(CurriculumActor actor, Guid id, string action, VersionInput input, CancellationToken ct)
        => !Version(input.Version) ? Invalid("version") : action is not ("publish" or "unpublish" or "archive")
            ? Task.FromResult(new CurriculumResult(Error: "curriculum.not_found")) : store.KanjiTransitionAsync(actor, id, action, input.Version!.Value, ct);
    public Task<CurriculumResult> ArchiveAsync(CurriculumActor actor, Guid id, VersionInput input, CancellationToken ct)
        => Version(input.Version) ? store.ArchiveKanjiAsync(actor, id, input.Version!.Value, ct) : Invalid("version");

    public static bool IsKanji(string? text)
    {
        if (text is null || text.EnumerateRunes().Count() != 1) return false;
        var n = text.EnumerateRunes().First().Value;
        return n is >= 0x3400 and <= 0x4DBF or >= 0x4E00 and <= 0x9FFF or >= 0xF900 and <= 0xFAFF
            or >= 0x20000 and <= 0x2FA1F or >= 0x30000 and <= 0x323AF;
    }
    private static bool Text(string? s, int max) => s is { Length: > 0 } && s.Length <= max;
    private static bool Readings(string[]? s) => s is { Length: <= 20 } && s.All(v => Text(v, 100)) && s.Distinct(StringComparer.Ordinal).Count() == s.Length;
    private static bool Version(Guid? v) => v.HasValue && v != Guid.Empty;
    private static bool Valid(CurriculumQuery q) => q.Page is >= 1 and <= 100000 && q.PageSize is >= 1 and <= 100 && q.Query.Length <= 100;
    private static CurriculumQuery Normalize(CurriculumQuery q) => q with { Query = q.Query.Trim() };
    private static string? Clean(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
    private static Task<CurriculumResult> Invalid(string field) => Task.FromResult(new CurriculumResult(Error: "validation_failed",
        Errors: new Dictionary<string, string[]> { [field] = ["Invalid value; see kanji contract limits."] }));
    [GeneratedRegex("^[a-z0-9]+(?:-[a-z0-9]+)*$", RegexOptions.CultureInvariant)]
    private static partial Regex Slug();
}
