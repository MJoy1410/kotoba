using System.Data;
using Kotoba.Application.Authorization;
using Kotoba.Application.Curriculum;
using Kotoba.Application.Kanji;
using Kotoba.Domain.Curriculum;
using Kotoba.Domain.Kanji;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Kotoba.Infrastructure.Curriculum;

public sealed partial class CurriculumStore
{
    private IQueryable<KanjiLesson> VisibleKanjiLessons() => from l in db.KanjiLessons
        join c in db.Courses on l.CourseId equals c.Id
        where l.Status == ContentStatus.Published && l.ArchivedAt == null && c.Status == ContentStatus.Published && c.ArchivedAt == null select l;
    private IQueryable<Guid> VisibleKanjiIds() => from i in db.KanjiLessonItems
        join l in VisibleKanjiLessons() on i.KanjiLessonId equals l.Id select i.KanjiId;

    public async Task<CurriculumResult> KanjiListAsync(CurriculumQuery query, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        var source = db.KanjiCharacters.AsNoTracking().Where(k => k.ArchivedAt == null);
        if (query.Query.Length > 0)
        {
            var text = query.Query.ToLowerInvariant();
            source = source.Where(k => k.Character.Contains(text) || k.HanViet.ToLower().Contains(text) || k.MeaningVi.ToLower().Contains(text));
        }
        var total = await source.CountAsync(ct);
        var rows = await source.OrderBy(k => k.Character).ThenBy(k => k.Id).Skip((query.Page - 1) * query.PageSize).Take(query.PageSize).ToArrayAsync(ct);
        await tx.CommitAsync(ct);
        return new(new CurriculumPage<KanjiView>(rows.Select(View).ToArray(), query.Page, query.PageSize, total));
    }

    public async Task<CurriculumResult> KanjiAsync(Guid id, bool editorial, CancellationToken ct)
    {
        var visible = VisibleKanjiIds();
        var row = await db.KanjiCharacters.AsNoTracking().SingleOrDefaultAsync(k => k.Id == id && k.ArchivedAt == null && (editorial || visible.Contains(k.Id)), ct);
        return row is null ? Error("not_found") : new(View(row));
    }

    public async Task<CurriculumResult> SaveKanjiAsync(CurriculumActor actor, Guid? id, KanjiInput input, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var gate = await AuthorizeAsync(actor, Permissions.ContentDraftWrite, false, ct);
        if (gate.Error is not null) return gate;
        var row = id.HasValue ? await db.KanjiCharacters.SingleOrDefaultAsync(k => k.Id == id, ct) : new KanjiCharacter();
        if (row is null) return Error("not_found");
        if (id.HasValue && row.Version != input.Version) return Error("changed");
        if (row.ArchivedAt is not null) return Error("archived");
        if (id.HasValue && await PublishedKanjiUsesAsync(row.Id, ct) && !await SharedWriterAsync(actor, gate, ct)) return Error("forbidden");
        var linkedSurfaces = await (from link in db.VocabularyKanji join v in db.VocabularyEntries on link.VocabularyId equals v.Id
                                    where link.KanjiId == row.Id select v.Surface).ToArrayAsync(ct);
        if (linkedSurfaces.Any(s => !s.Contains(input.Character!, StringComparison.Ordinal))) return Error("kanji_target");
        if (await (from i in db.KanjiLessonItems join l in db.KanjiLessons on i.KanjiLessonId equals l.Id join c in db.Courses on l.CourseId equals c.Id
                   where i.KanjiId == row.Id && c.JlptLevel != input.JlptLevel select i.KanjiId).AnyAsync(ct)) return Error("level_mismatch");
        row.Character = input.Character!; row.HanViet = input.HanViet!; row.MeaningVi = input.MeaningVi!;
        row.OnReadings = input.OnReadings!; row.KunReadings = input.KunReadings!; row.StrokeCount = input.StrokeCount;
        row.Mnemonic = input.Mnemonic; row.JlptLevel = input.JlptLevel!; row.Version = Guid.NewGuid(); row.UpdatedAt = DateTime.UtcNow;
        if (!id.HasValue) db.KanjiCharacters.Add(row);
        return await PersistKanjiAsync(View(row), ct);
    }

    public async Task<CurriculumResult> ArchiveKanjiAsync(CurriculumActor actor, Guid id, Guid version, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var gate = await AuthorizeAsync(actor, Permissions.ContentArchive, true, ct);
        if (gate.Error is not null) return gate;
        var row = await db.KanjiCharacters.SingleOrDefaultAsync(k => k.Id == id, ct);
        if (row is null) return Error("not_found");
        if (row.Version != version) return Error("changed");
        if (await PublishedKanjiUsesAsync(id, ct)) return Error("kanji_in_use");
        row.ArchivedAt ??= DateTime.UtcNow; row.UpdatedAt = DateTime.UtcNow; row.Version = Guid.NewGuid();
        return await PersistKanjiAsync(View(row), ct);
    }

    public async Task<CurriculumResult> KanjiLessonsAsync(Guid courseId, CurriculumQuery query, bool editorial, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        if (!await db.Courses.AnyAsync(c => c.Id == courseId && c.Kind == CourseKind.Kanji && (editorial || c.Status == ContentStatus.Published && c.ArchivedAt == null), ct)) return Error("not_found");
        var source = (editorial ? db.KanjiLessons.AsNoTracking() : VisibleKanjiLessons().AsNoTracking()).Where(l => l.CourseId == courseId);
        if (query.Query.Length > 0)
        {
            var text = query.Query.ToLowerInvariant();
            source = source.Where(l => l.Title.ToLower().Contains(text) || l.Slug.Contains(text));
        }
        var total = await source.CountAsync(ct);
        var rows = await source.OrderBy(l => l.SortOrder).ThenBy(l => l.Id).Skip((query.Page - 1) * query.PageSize).Take(query.PageSize).ToArrayAsync(ct);
        await tx.CommitAsync(ct);
        return new(new CurriculumPage<KanjiLessonView>(rows.Select(View).ToArray(), query.Page, query.PageSize, total));
    }

    public async Task<CurriculumResult> KanjiLessonAsync(Guid id, bool editorial, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        var row = await (editorial ? db.KanjiLessons.AsNoTracking() : VisibleKanjiLessons().AsNoTracking()).SingleOrDefaultAsync(l => l.Id == id, ct);
        if (row is null) return Error("not_found");
        var view = await KanjiContentAsync(row, editorial, ct);
        await tx.CommitAsync(ct);
        return new(view);
    }

    public async Task<CurriculumResult> SaveKanjiLessonAsync(CurriculumActor actor, Guid? id, Guid? courseId, KanjiLessonInput input, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var gate = await AuthorizeAsync(actor, Permissions.ContentDraftWrite, false, ct);
        if (gate.Error is not null) return gate;
        var row = id.HasValue ? await db.KanjiLessons.SingleOrDefaultAsync(l => l.Id == id, ct) : new KanjiLesson { CourseId = courseId!.Value };
        var valid = await EditableKanjiLessonAsync(row, input.Version, id.HasValue, gate.Value is true, ct);
        if (valid.Error is not null) return valid;
        row!.Slug = input.Slug!; row.Title = input.Title!; row.Description = input.Description; row.SortOrder = input.SortOrder!.Value;
        Touch(row);
        if (!id.HasValue) db.KanjiLessons.Add(row);
        return await PersistKanjiAsync(View(row), ct);
    }

    public async Task<CurriculumResult> KanjiItemsAsync(CurriculumActor actor, Guid id, KanjiItemsInput input, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var gate = await AuthorizeAsync(actor, Permissions.ContentDraftWrite, false, ct);
        if (gate.Error is not null) return gate;
        var row = await db.KanjiLessons.SingleOrDefaultAsync(l => l.Id == id, ct);
        var valid = await EditableKanjiLessonAsync(row, input.Version, true, gate.Value is true, ct);
        if (valid.Error is not null) return valid;
        var ids = input.Items!.Select(i => i.KanjiId).ToArray();
        var level = await db.Courses.Where(c => c.Id == row!.CourseId).Select(c => c.JlptLevel).SingleAsync(ct);
        if (await db.KanjiCharacters.CountAsync(k => ids.Contains(k.Id) && k.ArchivedAt == null, ct) != ids.Length) return Error("kanji_target");
        if (await db.KanjiCharacters.AnyAsync(k => ids.Contains(k.Id) && k.JlptLevel != level, ct)) return Error("level_mismatch");
        if (row!.Status == ContentStatus.Published && ids.Length == 0) return Error("kanji_items_required");
        var old = await db.KanjiLessonItems.Where(i => i.KanjiLessonId == id).ToArrayAsync(ct);
        // Move retained rows to unused legal orders before swapping; preserve their compound/example FKs.
        var occupied = old.Select(i => i.SortOrder).Concat(input.Items!.Select(i => i.SortOrder)).ToHashSet();
        var temporary = 1000000;
        foreach (var item in old.Where(i => ids.Contains(i.KanjiId)))
        {
            while (occupied.Contains(temporary)) temporary--;
            item.SortOrder = temporary; occupied.Add(temporary--);
        }
        await db.SaveChangesAsync(ct);
        await db.KanjiLessonItems.Where(i => i.KanjiLessonId == id && !ids.Contains(i.KanjiId)).ExecuteDeleteAsync(ct);
        foreach (var item in input.Items!)
        {
            var existing = old.SingleOrDefault(i => i.KanjiId == item.KanjiId);
            if (existing is null) db.KanjiLessonItems.Add(new KanjiLessonItem { KanjiLessonId = id, KanjiId = item.KanjiId, SortOrder = item.SortOrder });
            else existing.SortOrder = item.SortOrder;
        }
        Touch(row);
        await db.SaveChangesAsync(ct);
        var view = await KanjiContentAsync(row, true, ct);
        await tx.CommitAsync(ct);
        return new(view);
    }

    public async Task<CurriculumResult> KanjiTransitionAsync(CurriculumActor actor, Guid id, string action, Guid version, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var permission = action switch { "publish" => Permissions.ContentPublish, "unpublish" => Permissions.ContentUnpublish, _ => Permissions.ContentArchive };
        var gate = await AuthorizeAsync(actor, permission, action != "publish", ct);
        if (gate.Error is not null) return gate;
        var row = await db.KanjiLessons.SingleOrDefaultAsync(l => l.Id == id, ct);
        if (row is null) return Error("not_found");
        if (row.Version != version) return Error("changed");
        if (row.ArchivedAt is not null) return action == "archive" ? new(View(row)) : Error("archived");
        if (action == "publish")
        {
            if (!await db.Courses.AnyAsync(c => c.Id == row.CourseId && c.Status == ContentStatus.Published && c.ArchivedAt == null, ct)) return Error("course_unavailable");
            var items = await (from i in db.KanjiLessonItems join k in db.KanjiCharacters on i.KanjiId equals k.Id where i.KanjiLessonId == id select k).ToArrayAsync(ct);
            if (items.Length == 0) return Error("kanji_items_required");
            var level = await db.Courses.Where(c => c.Id == row.CourseId).Select(c => c.JlptLevel).SingleAsync(ct);
            if (items.Any(k => k.ArchivedAt is not null)) return Error("kanji_target");
            if (items.Any(k => k.JlptLevel != level)) return Error("level_mismatch");
            var contentValid = await ValidateKanjiPublicationAsync(id, ct);
            if (contentValid.Error is not null) return contentValid;
        }
        if (action == "archive") row.ArchivedAt = DateTime.UtcNow;
        else { row.Status = action == "publish" ? ContentStatus.Published : ContentStatus.Draft; row.PublishedAt = action == "publish" ? DateTime.UtcNow : null; }
        Touch(row);
        return await PersistKanjiAsync(View(row), ct);
    }

    public async Task<CurriculumResult> VocabularyKanjiAsync(Guid id, bool editorial, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        var visible = VisibleVocabularyIds();
        var row = await db.VocabularyEntries.AsNoTracking().SingleOrDefaultAsync(v => v.Id == id && v.ArchivedAt == null && (editorial || visible.Contains(v.Id)), ct);
        if (row is null) return Error("not_found");
        var items = await LinkedKanjiAsync(id, editorial, ct);
        await tx.CommitAsync(ct);
        return new(new VocabularyKanjiView(id, row.Version, items));
    }

    public async Task<CurriculumResult> LinkKanjiAsync(CurriculumActor actor, Guid id, VocabularyKanjiInput input, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var gate = await AuthorizeAsync(actor, Permissions.ContentDraftWrite, false, ct);
        if (gate.Error is not null) return gate;
        var row = await db.VocabularyEntries.SingleOrDefaultAsync(v => v.Id == id && v.ArchivedAt == null, ct);
        if (row is null) return Error("not_found");
        if (row.Version != input.Version) return Error("changed");
        if (await PublishedVocabularyUseAsync(id, ct) && !await SharedWriterAsync(actor, gate, ct)) return Error("forbidden");
        if (await db.KanjiLessonVocabulary.AnyAsync(l => l.VocabularyId == id && !input.KanjiIds!.Contains(l.KanjiId), ct)) return Error("kanji_target");
        var chars = await db.KanjiCharacters.Where(k => input.KanjiIds!.Contains(k.Id) && k.ArchivedAt == null).ToArrayAsync(ct);
        if (chars.Length != input.KanjiIds!.Length || chars.Any(k => !row.Surface.Contains(k.Character, StringComparison.Ordinal))) return Error("kanji_target");
        await db.VocabularyKanji.Where(l => l.VocabularyId == id).ExecuteDeleteAsync(ct);
        db.VocabularyKanji.AddRange(input.KanjiIds.Select(k => new VocabularyKanji { VocabularyId = id, KanjiId = k }));
        row.UpdatedAt = DateTime.UtcNow; row.Version = Guid.NewGuid();
        await db.SaveChangesAsync(ct);
        var view = new VocabularyKanjiView(id, row.Version, chars.OrderBy(k => k.Character).Select(View).ToArray());
        await tx.CommitAsync(ct);
        return new(view);
    }

    public async Task<CurriculumResult> KanjiVocabularyAsync(Guid id, CurriculumQuery query, bool editorial, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        var visible = VisibleKanjiIds();
        if (!await db.KanjiCharacters.AnyAsync(k => k.Id == id && k.ArchivedAt == null && (editorial || visible.Contains(id)), ct)) return Error("not_found");
        var wordIds = db.VocabularyKanji.Where(l => l.KanjiId == id).Select(l => l.VocabularyId);
        var available = VisibleVocabularyIds();
        var source = db.VocabularyEntries.AsNoTracking().Where(v => wordIds.Contains(v.Id) && v.ArchivedAt == null && (editorial || available.Contains(v.Id)));
        if (query.Query.Length > 0)
        {
            var text = query.Query.ToLowerInvariant();
            source = source.Where(v => v.Surface.Contains(text) || v.Reading.Contains(text) || v.MeaningVi.ToLower().Contains(text));
        }
        var total = await source.CountAsync(ct);
        var rows = await source.OrderBy(v => v.Surface).ThenBy(v => v.Id).Skip((query.Page - 1) * query.PageSize).Take(query.PageSize).ToArrayAsync(ct);
        var views = await VocabularyViewsAsync(rows, editorial, ct);
        await tx.CommitAsync(ct);
        return new(new CurriculumPage<VocabularyView>(views, query.Page, query.PageSize, total));
    }

    private async Task<KanjiView[]> LinkedKanjiAsync(Guid vocabularyId, bool editorial, CancellationToken ct)
    {
        var visible = VisibleKanjiIds();
        var rows = await (from link in db.VocabularyKanji join k in db.KanjiCharacters.AsNoTracking() on link.KanjiId equals k.Id
                          where link.VocabularyId == vocabularyId && k.ArchivedAt == null && (editorial || visible.Contains(k.Id)) orderby k.Character select k).ToArrayAsync(ct);
        return rows.Select(View).ToArray();
    }
    private async Task<KanjiLessonContentView> KanjiContentAsync(KanjiLesson row, bool editorial, CancellationToken ct)
    {
        var items = await (from i in db.KanjiLessonItems join k in db.KanjiCharacters.AsNoTracking() on i.KanjiId equals k.Id
                           where i.KanjiLessonId == row.Id && k.ArchivedAt == null orderby i.SortOrder select new { Entry = k, i.SortOrder }).ToArrayAsync(ct);
        return new(View(row), items.Select(i => new KanjiItemView(View(i.Entry), i.SortOrder)).ToArray(), await KanjiGroupsAsync(row.Id, editorial, ct));
    }
    private async Task<CurriculumResult> EditableKanjiLessonAsync(KanjiLesson? row, Guid? version, bool update, bool admin, CancellationToken ct)
    {
        if (row is null) return Error("not_found");
        if (update && row.Version != version) return Error("changed");
        if (row.ArchivedAt is not null) return Error("archived");
        if (row.Status == ContentStatus.Published && !admin) return Error("forbidden");
        var parent = await db.Courses.SingleOrDefaultAsync(c => c.Id == row.CourseId, ct);
        if (parent is null || parent.ArchivedAt is not null) return Error("course_unavailable");
        return parent.Kind == CourseKind.Kanji ? new() : Error("course_kind_mismatch");
    }
    private async Task<bool> PublishedVocabularyUseAsync(Guid id, CancellationToken ct) => await (from link in db.LessonVocabulary join l in db.Lessons on link.LessonId equals l.Id
        where link.VocabularyId == id && l.Status == ContentStatus.Published && l.ArchivedAt == null select l.Id).AnyAsync(ct) || await PublishedKanjiVocabularyLessons(id).AnyAsync(ct);
    private async Task<bool> PublishedKanjiUsesAsync(Guid id, CancellationToken ct)
        => await (from i in db.KanjiLessonItems join l in db.KanjiLessons on i.KanjiLessonId equals l.Id
                  where i.KanjiId == id && l.Status == ContentStatus.Published && l.ArchivedAt == null select l.Id).AnyAsync(ct)
        || await (from vk in db.VocabularyKanji join lv in db.LessonVocabulary on vk.VocabularyId equals lv.VocabularyId join l in db.Lessons on lv.LessonId equals l.Id
                  where vk.KanjiId == id && l.Status == ContentStatus.Published && l.ArchivedAt == null select l.Id).AnyAsync(ct);
    private async Task<bool> SharedWriterAsync(CurriculumActor actor, CurriculumResult gate, CancellationToken ct)
        => gate.Value is true && await HasPermissionAsync(actor.Id, Permissions.ContentSharedWrite, ct);
    private async Task<CurriculumResult> PersistKanjiAsync(object view, CancellationToken ct)
    {
        try { await db.SaveChangesAsync(ct); await db.Database.CurrentTransaction!.CommitAsync(ct); return new(view); }
        catch (DbUpdateConcurrencyException) { return Error("changed"); }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } pg
            && pg.ConstraintName is "ux_kanji_characters_character" or "ux_kanji_lessons_course_slug")
        { return Error(pg.ConstraintName == "ux_kanji_characters_character" ? "character_in_use" : "slug_in_use"); }
    }
    private static void Touch(KanjiLesson row) { row.UpdatedAt = DateTime.UtcNow; row.Version = Guid.NewGuid(); }
    private static KanjiView View(KanjiCharacter k) => new(k.Id, k.Character, k.HanViet, k.MeaningVi, k.OnReadings, k.KunReadings, k.StrokeCount, k.Mnemonic, k.JlptLevel, k.ArchivedAt, k.Version);
    private static KanjiLessonView View(KanjiLesson l) => new(l.Id, l.CourseId, l.Slug, l.Title, l.Description, l.SortOrder, l.Status.ToString(), l.PublishedAt, l.ArchivedAt, l.Version);
}
