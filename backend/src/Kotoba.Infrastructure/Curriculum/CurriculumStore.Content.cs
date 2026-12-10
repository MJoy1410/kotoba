using System.Data;
using Kotoba.Application.Authorization;
using Kotoba.Application.Curriculum;
using Kotoba.Domain.Curriculum;
using Microsoft.EntityFrameworkCore;

namespace Kotoba.Infrastructure.Curriculum;

public sealed partial class CurriculumStore
{
    private IQueryable<Guid> VisibleVocabularyIds() => (from link in db.LessonVocabulary
        join lesson in db.Lessons on link.LessonId equals lesson.Id
        join course in db.Courses on lesson.CourseId equals course.Id
        join entry in db.VocabularyEntries on link.VocabularyId equals entry.Id
        where lesson.Status == ContentStatus.Published && lesson.ArchivedAt == null
            && course.Status == ContentStatus.Published && course.ArchivedAt == null && entry.ArchivedAt == null
        select entry.Id).Union(VisibleKanjiVocabularyIds());

    public async Task<CurriculumResult> VocabularyListAsync(CurriculumQuery query, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        var source = db.VocabularyEntries.AsNoTracking().Where(v => v.ArchivedAt == null);
        if (query.Query.Length > 0)
        {
            var text = query.Query.ToLowerInvariant();
            source = source.Where(v => v.Surface.ToLower().Contains(text) || v.Reading.ToLower().Contains(text) || v.MeaningVi.ToLower().Contains(text));
        }
        var count = await source.CountAsync(ct);
        var rows = await source.OrderBy(v => v.Surface).ThenBy(v => v.Id).Skip((query.Page - 1) * query.PageSize).Take(query.PageSize).ToArrayAsync(ct);
        var views = await VocabularyViewsAsync(rows, true, ct);
        await tx.CommitAsync(ct);
        return new(new CurriculumPage<VocabularyView>(views, query.Page, query.PageSize, count));
    }

    public async Task<CurriculumResult> VocabularyAsync(Guid id, bool editorial, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        var visible = VisibleVocabularyIds();
        var row = await db.VocabularyEntries.AsNoTracking().SingleOrDefaultAsync(v => v.Id == id && v.ArchivedAt == null && (editorial || visible.Contains(v.Id)), ct);
        if (row is null) return Error("not_found");
        var view = (await VocabularyViewsAsync([row], editorial, ct))[0];
        await tx.CommitAsync(ct);
        return new(view);
    }

    public async Task<CurriculumResult> ContentAsync(Guid lessonId, bool editorial, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        var lesson = await (from l in db.Lessons.AsNoTracking() join c in db.Courses on l.CourseId equals c.Id
                            where l.Id == lessonId && (editorial || l.Status == ContentStatus.Published && l.ArchivedAt == null && c.Status == ContentStatus.Published && c.ArchivedAt == null)
                            select l).SingleOrDefaultAsync(ct);
        if (lesson is null) return Error("not_found");
        var content = await ContentViewAsync(lesson, editorial, ct);
        await tx.CommitAsync(ct);
        return new(content);
    }

    public async Task<CurriculumResult> SaveVocabularyAsync(CurriculumActor actor, Guid? id, VocabularyInput input, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var gate = await AuthorizeAsync(actor, Permissions.ContentDraftWrite, false, ct);
        if (gate.Error is not null) return gate;
        var entry = id.HasValue ? await db.VocabularyEntries.SingleOrDefaultAsync(v => v.Id == id, ct) : new VocabularyEntry();
        if (entry is null || entry.ArchivedAt is not null) return Error("not_found");
        if (id.HasValue && entry.Version != input.Version) return Error("changed");
        var publishedUses = await (from link in db.LessonVocabulary join lesson in db.Lessons on link.LessonId equals lesson.Id
                                   where link.VocabularyId == entry.Id && lesson.Status == ContentStatus.Published && lesson.ArchivedAt == null
                                   select lesson.Id).ToArrayAsync(ct);
        if (await PublishedVocabularyUseAsync(entry.Id, ct) && (gate.Value is not true || !await HasPermissionAsync(actor.Id, Permissions.ContentSharedWrite, ct))) return Error("forbidden");
        if (id.HasValue && await (from link in db.LessonVocabulary join l in db.Lessons on link.LessonId equals l.Id join c in db.Courses on l.CourseId equals c.Id
                                 where link.VocabularyId == entry.Id && c.JlptLevel != input.JlptLevel select l.Id).AnyAsync(ct)) return Error("level_mismatch");
        if (id.HasValue && await (from link in db.KanjiLessonVocabulary join l in db.KanjiLessons on link.KanjiLessonId equals l.Id join c in db.Courses on l.CourseId equals c.Id
                                 where link.VocabularyId == entry.Id && c.JlptLevel != input.JlptLevel select l.Id).AnyAsync(ct)) return Error("level_mismatch");
        var kanjiUses = await PublishedKanjiVocabularyLessons(entry.Id).Distinct().ToArrayAsync(ct);
        foreach (var lessonId in kanjiUses)
        {
            var linked = await db.KanjiLessonVocabulary.Where(l => l.KanjiLessonId == lessonId).Select(l => l.VocabularyId).ToArrayAsync(ct);
            if (!Targets(input.Examples!).All(linked.Contains)) return Error("annotation_links_required");
        }
        var targets = await ValidateTargetsAsync(input.Examples!, ct);
        if (targets.Error is not null) return targets;
        if (id.HasValue && await db.ExampleAnnotations.AnyAsync(a => a.VocabularyId == entry.Id && a.Text != input.Surface, ct)) return Error("annotation_target");
        foreach (var lessonId in publishedUses)
        {
            var linked = await db.LessonVocabulary.Where(l => l.LessonId == lessonId).Select(l => l.VocabularyId).ToArrayAsync(ct);
            if (!Targets(input.Examples!).All(linked.Contains)) return Error("annotation_links_required");
        }
        var linkedKanji = await (from link in db.VocabularyKanji join k in db.KanjiCharacters on link.KanjiId equals k.Id
                                 where link.VocabularyId == entry.Id select k.Character).ToArrayAsync(ct);
        if (linkedKanji.Any(k => !input.Surface!.Contains(k, StringComparison.Ordinal))) return Error("kanji_target");
        entry.Surface = input.Surface!; entry.Reading = input.Reading!; entry.MeaningVi = input.MeaningVi!;
        entry.PartOfSpeech = input.PartOfSpeech!; entry.JlptLevel = input.JlptLevel!; entry.UsageNote = input.UsageNote;
        entry.UpdatedAt = DateTime.UtcNow; entry.Version = Guid.NewGuid();
        if (!id.HasValue) db.VocabularyEntries.Add(entry);
        else await DeleteVocabularyExamplesAsync(entry.Id, ct);
        AddVocabularyExamples(entry.Id, input.Examples!);
        var result = await SaveContentAsync(ct);
        if (result.Error is not null) return result;
        var view = (await VocabularyViewsAsync([entry], true, ct))[0];
        await tx.CommitAsync(ct);
        return new(view);
    }

    public async Task<CurriculumResult> LinkVocabularyAsync(CurriculumActor actor, Guid lessonId, VocabularyLinksInput input, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var gate = await AuthorizeAsync(actor, Permissions.ContentDraftWrite, false, ct);
        if (gate.Error is not null) return gate;
        var lesson = await db.Lessons.SingleOrDefaultAsync(l => l.Id == lessonId, ct);
        var edit = await EditableLessonAsync(lesson, input.Version!.Value, gate.Value is true, ct);
        if (edit.Error is not null) return edit;
        var ids = input.Items!.Select(x => x.VocabularyId).ToArray();
        var level = await db.Courses.Where(c => c.Id == lesson!.CourseId).Select(c => c.JlptLevel).SingleAsync(ct);
        if (await db.VocabularyEntries.CountAsync(v => ids.Contains(v.Id) && v.ArchivedAt == null, ct) != ids.Length) return Error("annotation_target");
        if (await db.VocabularyEntries.AnyAsync(v => ids.Contains(v.Id) && v.JlptLevel != level, ct)) return Error("level_mismatch");
        await db.LessonVocabulary.Where(l => l.LessonId == lessonId).ExecuteDeleteAsync(ct);
        db.LessonVocabulary.AddRange(input.Items!.Select(x => new LessonVocabulary { LessonId = lessonId, VocabularyId = x.VocabularyId, SortOrder = x.SortOrder, Category = x.Category }));
        Touch(lesson!);
        await db.SaveChangesAsync(ct);
        if (lesson!.Status == ContentStatus.Published)
        {
            var valid = await ValidatePublicationAsync(lessonId, ct);
            if (valid.Error is not null) return valid;
        }
        var view = await ContentViewAsync(lesson, true, ct);
        await tx.CommitAsync(ct);
        return new(view);
    }

    public async Task<CurriculumResult> SaveGrammarAsync(CurriculumActor actor, Guid? id, Guid? lessonId, GrammarInput input, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var gate = await AuthorizeAsync(actor, Permissions.ContentDraftWrite, false, ct);
        if (gate.Error is not null) return gate;
        var grammar = id.HasValue ? await db.GrammarPoints.SingleOrDefaultAsync(g => g.Id == id, ct) : new GrammarPoint { LessonId = lessonId!.Value };
        if (grammar is null) return Error("not_found");
        var lesson = await db.Lessons.SingleOrDefaultAsync(l => l.Id == grammar.LessonId, ct);
        var edit = await EditableLessonAsync(lesson, input.Version!.Value, gate.Value is true, ct);
        if (edit.Error is not null) return edit;
        if (!id.HasValue && await db.GrammarPoints.CountAsync(g => g.LessonId == grammar.LessonId, ct) >= 50) return Error("limit_reached");
        var targets = await ValidateTargetsAsync(input.Examples!, ct);
        if (targets.Error is not null) return targets;
        grammar.Title = input.Title!; grammar.Pattern = input.Pattern!; grammar.ExplanationVi = input.ExplanationVi!; grammar.SortOrder = input.SortOrder!.Value;
        if (!id.HasValue) db.GrammarPoints.Add(grammar);
        else await DeleteGrammarExamplesAsync(grammar.Id, ct);
        AddGrammarExamples(grammar.Id, input.Examples!);
        Touch(lesson!);
        var result = await SaveContentAsync(ct, grammar.LessonId, lesson!.Status == ContentStatus.Published);
        if (result.Error is not null) return result;
        var view = await ContentViewAsync(lesson, true, ct);
        await tx.CommitAsync(ct);
        return new(view);
    }

    public async Task<CurriculumResult> RemoveGrammarAsync(CurriculumActor actor, Guid id, Guid version, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var gate = await AuthorizeAsync(actor, Permissions.ContentDraftWrite, false, ct);
        if (gate.Error is not null) return gate;
        var grammar = await db.GrammarPoints.SingleOrDefaultAsync(g => g.Id == id, ct);
        if (grammar is null) return Error("not_found");
        var lesson = await db.Lessons.SingleOrDefaultAsync(l => l.Id == grammar.LessonId, ct);
        var edit = await EditableLessonAsync(lesson, version, gate.Value is true, ct);
        if (edit.Error is not null) return edit;
        await DeleteGrammarExamplesAsync(id, ct); db.GrammarPoints.Remove(grammar); Touch(lesson!);
        var result = await SaveContentAsync(ct);
        if (result.Error is not null) return result;
        var view = await ContentViewAsync(lesson!, true, ct);
        await tx.CommitAsync(ct);
        return new(view);
    }

    private async Task<CurriculumResult> EditableLessonAsync(Lesson? lesson, Guid version, bool admin, CancellationToken ct)
    {
        if (lesson is null) return Error("not_found");
        if (lesson.Version != version) return Error("changed");
        if (lesson.ArchivedAt is not null) return Error("archived");
        if (lesson.Status == ContentStatus.Published && !admin) return Error("forbidden");
        return await db.Courses.AnyAsync(c => c.Id == lesson.CourseId && c.ArchivedAt == null, ct) ? new() : Error("course_unavailable");
    }

    private async Task<bool> HasPermissionAsync(Guid userId, string permission, CancellationToken ct) => await (from member in db.UserRoles join claim in db.RoleClaims on member.RoleId equals claim.RoleId
        where member.UserId == userId && claim.ClaimType == Permissions.ClaimType && claim.ClaimValue == permission select member.UserId).AnyAsync(ct);

    private static Guid[] Targets(IEnumerable<ExampleInput> examples) => examples.SelectMany(e => e.Segments ?? []).Where(s => s.VocabularyId.HasValue).Select(s => s.VocabularyId!.Value).Distinct().ToArray();
    private async Task<CurriculumResult> ValidateTargetsAsync(ExampleInput[] examples, CancellationToken ct)
    {
        var ids = Targets(examples);
        var targets = await db.VocabularyEntries.AsNoTracking().Where(v => ids.Contains(v.Id) && v.ArchivedAt == null).ToDictionaryAsync(v => v.Id, ct);
        if (targets.Count != ids.Length || examples.SelectMany(e => e.Segments ?? []).Any(s => s.VocabularyId.HasValue && targets[s.VocabularyId.Value].Surface != s.Text))
            return Error("annotation_target");
        return new();
    }

    private async Task<CurriculumResult> ValidatePublicationAsync(Guid lessonId, CancellationToken ct)
    {
        var linked = await (from link in db.LessonVocabulary join v in db.VocabularyEntries on link.VocabularyId equals v.Id
                            where link.LessonId == lessonId select v).ToArrayAsync(ct);
        var ids = linked.Select(v => v.Id).ToArray();
        var level = await (from l in db.Lessons join c in db.Courses on l.CourseId equals c.Id where l.Id == lessonId select c.JlptLevel).SingleAsync(ct);
        if (linked.Any(v => v.ArchivedAt is not null || v.JlptLevel != level)) return Error("level_mismatch");
        var vocabExamples = await db.VocabularyExamples.AsNoTracking().Where(e => ids.Contains(e.VocabularyId)).ToArrayAsync(ct);
        var grammarIds = await db.GrammarPoints.Where(g => g.LessonId == lessonId).Select(g => g.Id).ToArrayAsync(ct);
        var grammarExamples = await db.GrammarExamples.AsNoTracking().Where(e => grammarIds.Contains(e.GrammarPointId)).ToArrayAsync(ct);
        var veIds = vocabExamples.Select(e => e.Id).ToArray(); var geIds = grammarExamples.Select(e => e.Id).ToArray();
        var annotations = await db.ExampleAnnotations.AsNoTracking().Where(a => a.VocabularyExampleId.HasValue && veIds.Contains(a.VocabularyExampleId.Value)
            || a.GrammarExampleId.HasValue && geIds.Contains(a.GrammarExampleId.Value)).ToArrayAsync(ct);
        if (annotations.Any(a => a.VocabularyId.HasValue && (!ids.Contains(a.VocabularyId.Value) || linked.Single(v => v.Id == a.VocabularyId.Value).Surface != a.Text))) return Error("annotation_links_required");
        foreach (var e in vocabExamples)
            if (!LessonContentUseCases.ValidExample(new(e.SentenceJa, e.Reading, e.TranslationVi, e.SortOrder, annotations.Where(a => a.VocabularyExampleId == e.Id).OrderBy(a => a.SortOrder).Select(Segment).ToArray()))) return Error("annotation_target");
        foreach (var e in grammarExamples)
            if (!LessonContentUseCases.ValidExample(new(e.SentenceJa, e.Reading, e.TranslationVi, e.SortOrder, annotations.Where(a => a.GrammarExampleId == e.Id).OrderBy(a => a.SortOrder).Select(Segment).ToArray()))) return Error("annotation_target");
        return new();
    }

    private async Task<CurriculumResult> SaveContentAsync(CancellationToken ct, Guid lessonId = default, bool validate = false)
    {
        try
        {
            await db.SaveChangesAsync(ct);
            if (validate) { var result = await ValidatePublicationAsync(lessonId, ct); if (result.Error is not null) return result; }
            return new();
        }
        catch (DbUpdateConcurrencyException) { return Error("changed"); }
        catch (DbUpdateException ex) when (ex.InnerException is Npgsql.PostgresException { SqlState: Npgsql.PostgresErrorCodes.UniqueViolation, ConstraintName: "ux_grammar_points_order" })
        { return Error("order_in_use"); }
    }

    private async Task DeleteVocabularyExamplesAsync(Guid id, CancellationToken ct)
    {
        var examples = db.VocabularyExamples.Where(e => e.VocabularyId == id).Select(e => e.Id);
        await db.ExampleAnnotations.Where(a => a.VocabularyExampleId.HasValue && examples.Contains(a.VocabularyExampleId.Value)).ExecuteDeleteAsync(ct);
        await db.VocabularyExamples.Where(e => e.VocabularyId == id).ExecuteDeleteAsync(ct);
    }
    private async Task DeleteGrammarExamplesAsync(Guid id, CancellationToken ct)
    {
        var examples = db.GrammarExamples.Where(e => e.GrammarPointId == id).Select(e => e.Id);
        await db.ExampleAnnotations.Where(a => a.GrammarExampleId.HasValue && examples.Contains(a.GrammarExampleId.Value)).ExecuteDeleteAsync(ct);
        await db.GrammarExamples.Where(e => e.GrammarPointId == id).ExecuteDeleteAsync(ct);
    }
    private void AddVocabularyExamples(Guid id, ExampleInput[] input)
    {
        foreach (var e in input)
        {
            var example = new VocabularyExample { VocabularyId = id, SentenceJa = e.SentenceJa!, Reading = e.Reading!, TranslationVi = e.TranslationVi!, SortOrder = e.SortOrder!.Value };
            db.VocabularyExamples.Add(example); AddAnnotations(e.Segments ?? [], example.Id, null);
        }
    }
    private void AddGrammarExamples(Guid id, ExampleInput[] input)
    {
        foreach (var e in input)
        {
            var example = new GrammarExample { GrammarPointId = id, SentenceJa = e.SentenceJa!, Reading = e.Reading!, TranslationVi = e.TranslationVi!, SortOrder = e.SortOrder!.Value };
            db.GrammarExamples.Add(example); AddAnnotations(e.Segments ?? [], null, example.Id);
        }
    }
    private void AddAnnotations(SegmentInput[] segments, Guid? vocabularyExampleId, Guid? grammarExampleId)
    {
        db.ExampleAnnotations.AddRange(segments.Select((s, i) => new ExampleAnnotation { VocabularyExampleId = vocabularyExampleId, GrammarExampleId = grammarExampleId,
            SortOrder = i, Text = s.Text!, Reading = s.Reading, VocabularyId = s.VocabularyId }));
    }
    private static void Touch(Lesson lesson) { lesson.UpdatedAt = DateTime.UtcNow; lesson.Version = Guid.NewGuid(); }
    private static SegmentInput Segment(ExampleAnnotation a) => new(a.Text, a.Reading, a.VocabularyId);

    private async Task<VocabularyView[]> VocabularyViewsAsync(VocabularyEntry[] rows, bool editorial, CancellationToken ct)
    {
        var ids = rows.Select(v => v.Id).ToArray();
        var examples = await db.VocabularyExamples.AsNoTracking().Where(e => ids.Contains(e.VocabularyId)).OrderBy(e => e.SortOrder).ToArrayAsync(ct);
        var exampleIds = examples.Select(e => e.Id).ToArray();
        var annotations = await db.ExampleAnnotations.AsNoTracking().Where(a => a.VocabularyExampleId.HasValue && exampleIds.Contains(a.VocabularyExampleId.Value)).OrderBy(a => a.SortOrder).ToArrayAsync(ct);
        var visible = editorial ? [] : await VisibleVocabularyIds().Distinct().ToArrayAsync(ct);
        return rows.Select(v => new VocabularyView(v.Id, v.Surface, v.Reading, v.MeaningVi, v.PartOfSpeech, v.JlptLevel, v.UsageNote, v.Version,
            examples.Where(e => e.VocabularyId == v.Id).Select(e => new ExampleView(e.Id, e.SentenceJa, e.Reading, e.TranslationVi, e.SortOrder,
                annotations.Where(a => a.VocabularyExampleId == e.Id).Select(a => new SegmentView(a.Text, a.Reading, editorial || a.VocabularyId.HasValue && visible.Contains(a.VocabularyId.Value) ? a.VocabularyId : null)).ToArray())).ToArray())).ToArray();
    }

    private async Task<LessonContentView> ContentViewAsync(Lesson lesson, bool editorial, CancellationToken ct)
    {
        var links = await db.LessonVocabulary.AsNoTracking().Where(l => l.LessonId == lesson.Id).OrderBy(l => l.SortOrder).ToArrayAsync(ct);
        var ids = links.Select(l => l.VocabularyId).ToArray();
        var entries = await db.VocabularyEntries.AsNoTracking().Where(v => ids.Contains(v.Id) && (editorial || v.ArchivedAt == null)).ToArrayAsync(ct);
        var vocabulary = await VocabularyViewsAsync(entries, editorial, ct);
        var grammar = await db.GrammarPoints.AsNoTracking().Where(g => g.LessonId == lesson.Id).OrderBy(g => g.SortOrder).ToArrayAsync(ct);
        var gIds = grammar.Select(g => g.Id).ToArray();
        var examples = await db.GrammarExamples.AsNoTracking().Where(e => gIds.Contains(e.GrammarPointId)).OrderBy(e => e.SortOrder).ToArrayAsync(ct);
        var eIds = examples.Select(e => e.Id).ToArray();
        var annotations = await db.ExampleAnnotations.AsNoTracking().Where(a => a.GrammarExampleId.HasValue && eIds.Contains(a.GrammarExampleId.Value)).OrderBy(a => a.SortOrder).ToArrayAsync(ct);
        var visible = editorial ? [] : await VisibleVocabularyIds().Distinct().ToArrayAsync(ct);
        return new(View(lesson), links.Where(l => vocabulary.Any(v => v.Id == l.VocabularyId)).Select(l => new LinkedVocabularyView(vocabulary.Single(v => v.Id == l.VocabularyId), l.SortOrder, l.Category)).ToArray(),
            grammar.Select(g => new GrammarView(g.Id, g.Title, g.Pattern, g.ExplanationVi, g.SortOrder, examples.Where(e => e.GrammarPointId == g.Id).Select(e => new ExampleView(e.Id, e.SentenceJa, e.Reading, e.TranslationVi, e.SortOrder,
                annotations.Where(a => a.GrammarExampleId == e.Id).Select(a => new SegmentView(a.Text, a.Reading, editorial || a.VocabularyId.HasValue && visible.Contains(a.VocabularyId.Value) ? a.VocabularyId : null)).ToArray())).ToArray())).ToArray());
    }
}
