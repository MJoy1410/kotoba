using Kotoba.Application.Authorization;
using Kotoba.Application.Curriculum;
using Kotoba.Application.Kanji;
using Kotoba.Domain.Curriculum;
using Kotoba.Domain.Kanji;
using Microsoft.EntityFrameworkCore;

namespace Kotoba.Infrastructure.Curriculum;

public sealed partial class CurriculumStore
{
    private IQueryable<Guid> VisibleKanjiVocabularyIds() => from link in db.KanjiLessonVocabulary
        join lesson in VisibleKanjiLessons() on link.KanjiLessonId equals lesson.Id
        join entry in db.VocabularyEntries on link.VocabularyId equals entry.Id
        join k in db.KanjiCharacters on link.KanjiId equals k.Id
        where entry.ArchivedAt == null && k.ArchivedAt == null select entry.Id;

    private IQueryable<Guid> PublishedKanjiVocabularyLessons(Guid vocabularyId) => from link in db.KanjiLessonVocabulary
        join lesson in db.KanjiLessons on link.KanjiLessonId equals lesson.Id
        where link.VocabularyId == vocabularyId && lesson.Status == ContentStatus.Published && lesson.ArchivedAt == null select lesson.Id;

    public async Task<CurriculumResult> SaveKanjiContentAsync(CurriculumActor actor, Guid id, KanjiContentInput input, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var gate = await AuthorizeAsync(actor, Permissions.ContentDraftWrite, false, ct);
        if (gate.Error is not null) return gate;
        var lesson = await db.KanjiLessons.SingleOrDefaultAsync(l => l.Id == id, ct);
        var editable = await EditableKanjiLessonAsync(lesson, input.Version, true, gate.Value is true, ct);
        if (editable.Error is not null) return editable;
        var groups = input.Groups!;
        var members = await (from item in db.KanjiLessonItems join k in db.KanjiCharacters on item.KanjiId equals k.Id
                             where item.KanjiLessonId == id && k.ArchivedAt == null select k).ToDictionaryAsync(k => k.Id, ct);
        if (groups.Any(g => !members.ContainsKey(g.KanjiId))) return Error("kanji_target");
        var ids = groups.SelectMany(g => g.Vocabulary!).Select(v => v.VocabularyId).Distinct().ToArray();
        var words = await db.VocabularyEntries.AsNoTracking().Where(v => ids.Contains(v.Id) && v.ArchivedAt == null).ToDictionaryAsync(v => v.Id, ct);
        if (words.Count != ids.Length) return Error("kanji_target");
        var level = await db.Courses.Where(c => c.Id == lesson!.CourseId).Select(c => c.JlptLevel).SingleAsync(ct);
        if (words.Values.Any(v => v.JlptLevel != level)) return Error("level_mismatch");
        var links = await db.VocabularyKanji.Where(v => ids.Contains(v.VocabularyId)).ToArrayAsync(ct);
        foreach (var group in groups)
            if (group.Vocabulary!.Any(v => !words[v.VocabularyId].Surface.Contains(members[group.KanjiId].Character, StringComparison.Ordinal)
                || !links.Any(l => l.KanjiId == group.KanjiId && l.VocabularyId == v.VocabularyId))) return Error("kanji_target");

        await db.KanjiLessonVocabulary.Where(l => l.KanjiLessonId == id).ExecuteDeleteAsync(ct);
        await db.KanjiLessonExamples.Where(e => e.KanjiLessonId == id).ExecuteDeleteAsync(ct);
        foreach (var group in groups)
        {
            db.KanjiLessonVocabulary.AddRange(group.Vocabulary!.Select(v => new KanjiLessonVocabulary { KanjiLessonId = id, KanjiId = group.KanjiId,
                VocabularyId = v.VocabularyId, SortOrder = v.SortOrder, Category = v.Category }));
            db.KanjiLessonExamples.AddRange(group.Examples!.Select(e => new KanjiLessonExample { KanjiLessonId = id, KanjiId = group.KanjiId,
                SentenceJa = e.SentenceJa!, Reading = e.Reading!, TranslationVi = e.TranslationVi!, SortOrder = e.SortOrder }));
        }
        Touch(lesson!);
        await db.SaveChangesAsync(ct);
        if (lesson!.Status == ContentStatus.Published)
        {
            var valid = await ValidateKanjiPublicationAsync(id, ct);
            if (valid.Error is not null) return valid;
        }
        var result = await KanjiContentAsync(lesson, true, ct);
        await tx.CommitAsync(ct);
        return new(result);
    }

    private async Task<CurriculumResult> ValidateKanjiPublicationAsync(Guid lessonId, CancellationToken ct)
    {
        var level = await (from l in db.KanjiLessons join c in db.Courses on l.CourseId equals c.Id where l.Id == lessonId select c.JlptLevel).SingleAsync(ct);
        var rows = await (from link in db.KanjiLessonVocabulary join v in db.VocabularyEntries on link.VocabularyId equals v.Id
                          join k in db.KanjiCharacters on link.KanjiId equals k.Id where link.KanjiLessonId == lessonId
                          select new { Entry = v, Kanji = k }).ToArrayAsync(ct);
        if (rows.Any(r => r.Entry.ArchivedAt is not null || r.Kanji.ArchivedAt is not null || !r.Entry.Surface.Contains(r.Kanji.Character, StringComparison.Ordinal))) return Error("kanji_target");
        if (rows.Any(r => r.Entry.JlptLevel != level)) return Error("level_mismatch");
        var ids = rows.Select(r => r.Entry.Id).Distinct().ToArray();
        var memberships = await db.VocabularyKanji.Where(v => ids.Contains(v.VocabularyId)).ToArrayAsync(ct);
        if (rows.Any(r => !memberships.Any(m => m.KanjiId == r.Kanji.Id && m.VocabularyId == r.Entry.Id))) return Error("kanji_target");
        var examples = db.VocabularyExamples.Where(e => ids.Contains(e.VocabularyId)).Select(e => e.Id);
        if (await db.ExampleAnnotations.AnyAsync(a => a.VocabularyExampleId.HasValue && examples.Contains(a.VocabularyExampleId.Value)
            && a.VocabularyId.HasValue && !ids.Contains(a.VocabularyId.Value), ct)) return Error("annotation_links_required");
        return new();
    }

    private async Task<KanjiStudyGroupView[]> KanjiGroupsAsync(Guid lessonId, bool editorial, CancellationToken ct)
    {
        var links = await db.KanjiLessonVocabulary.AsNoTracking().Where(l => l.KanjiLessonId == lessonId).OrderBy(l => l.SortOrder).ToArrayAsync(ct);
        var ids = links.Select(l => l.VocabularyId).Distinct().ToArray();
        var rows = await db.VocabularyEntries.AsNoTracking().Where(v => ids.Contains(v.Id) && v.ArchivedAt == null).ToArrayAsync(ct);
        var words = (await VocabularyViewsAsync(rows, editorial, ct)).ToDictionary(v => v.Id);
        var examples = await db.KanjiLessonExamples.AsNoTracking().Where(e => e.KanjiLessonId == lessonId).OrderBy(e => e.SortOrder).ToArrayAsync(ct);
        return links.Select(l => l.KanjiId).Concat(examples.Select(e => e.KanjiId)).Distinct().Select(id => new KanjiStudyGroupView(id,
            links.Where(l => l.KanjiId == id && words.ContainsKey(l.VocabularyId)).Select(l => new LinkedVocabularyView(words[l.VocabularyId], l.SortOrder, l.Category)).ToArray(),
            examples.Where(e => e.KanjiId == id).Select(e => new ExampleView(e.Id, e.SentenceJa, e.Reading, e.TranslationVi, e.SortOrder, [])).ToArray())).ToArray();
    }
}
