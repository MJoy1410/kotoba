using Kotoba.Application.Authorization;
using Kotoba.Application.Curriculum;
using Kotoba.Application.Learning;
using Kotoba.Domain.Curriculum;
using Kotoba.Domain.Learning;
using Microsoft.EntityFrameworkCore;

namespace Kotoba.Infrastructure.Curriculum;

public sealed partial class CurriculumStore
{
    private Task<bool> PersonalVisibleAsync(Guid id, bool kanji, CancellationToken ct) => kanji
        ? (from l in db.KanjiLessons join c in db.Courses on l.CourseId equals c.Id
           where l.Id == id && l.Status == ContentStatus.Published && l.ArchivedAt == null && c.Status == ContentStatus.Published && c.ArchivedAt == null select l.Id).AnyAsync(ct)
        : (from l in db.Lessons join c in db.Courses on l.CourseId equals c.Id
           where l.Id == id && l.Status == ContentStatus.Published && l.ArchivedAt == null && c.Status == ContentStatus.Published && c.ArchivedAt == null select l.Id).AnyAsync(ct);

    public async Task<CurriculumResult> PersonalAsync(CurriculumActor actor, Guid id, bool kanji, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var gate = await AuthorizeAsync(actor, Permissions.LearningUse, false, ct);
        if (gate.Error is not null) return gate;
        if (!await PersonalVisibleAsync(id, kanji, ct)) return Error("not_found");
        var target = (await SectionTargetsAsync(null, id, kanji, ct)).Single();
        string[] done = [];
        ProgressView? progress;
        NoteView? note = null;
        if (kanji)
        {
            var row = await db.UserKanjiLessonProgress.AsNoTracking().SingleOrDefaultAsync(p => p.UserId == actor.Id && p.KanjiLessonId == id, ct);
            progress = row is null ? null : View(row);
            done = row?.CompletedSections ?? [];
            var saved = await db.UserKanjiLessonNotes.AsNoTracking().SingleOrDefaultAsync(p => p.UserId == actor.Id && p.KanjiLessonId == id, ct);
            note = saved is null ? null : View(saved);
        }
        else
        {
            var row = await db.UserLessonProgress.AsNoTracking().SingleOrDefaultAsync(p => p.UserId == actor.Id && p.LessonId == id, ct);
            progress = row is null ? null : View(row);
            done = row?.CompletedSections ?? [];
            var saved = await db.UserLessonNotes.AsNoTracking().SingleOrDefaultAsync(p => p.UserId == actor.Id && p.LessonId == id, ct);
            note = saved is null ? null : View(saved);
        }
        var sections = Sections(target, kanji, done, progress?.CompletedAt is not null);
        var course = await CoursePercentageAsync(actor.Id, target.CourseId, kanji, ct);
        await tx.CommitAsync(ct);
        return new(new PersonalLearningView(progress, note, sections, Math.Round(100m * Fraction(sections), 2), course));
    }

    public async Task<CurriculumResult> ProgressAsync(CurriculumActor actor, Guid id, bool kanji, ProgressInput input, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var gate = await AuthorizeAsync(actor, Permissions.LearningUse, false, ct);
        if (gate.Error is not null) return gate;
        if (!await PersonalVisibleAsync(id, kanji, ct)) return Error("not_found");
        var target = (await SectionTargetsAsync(null, id, kanji, ct)).Single();
        var available = Sections(target, kanji, [], false);
        if (input.Action == "section" && !available.Any(s => s.Key == input.Section)) return new(Error: "validation_failed");
        var now = new DateTime(DateTime.UtcNow.Ticks / 10 * 10, DateTimeKind.Utc);
        if (kanji)
        {
            var row = await db.UserKanjiLessonProgress.SingleOrDefaultAsync(p => p.UserId == actor.Id && p.KanjiLessonId == id, ct);
            if (row?.Version != input.Version) return Error("changed");
            if (row is null) { row = new() { UserId = actor.Id, KanjiLessonId = id, StartedAt = now }; db.UserKanjiLessonProgress.Add(row); }
            row.LastStudiedAt = now;
            (row.CompletedSections, row.CompletedAt) = ApplySections(row.CompletedSections, row.CompletedAt, Sections(target, kanji, row.CompletedSections, row.CompletedAt is not null), input, now);
            row.Version = Guid.NewGuid();
            return await PersistAsync(View(row), ct);
        }
        else
        {
            var row = await db.UserLessonProgress.SingleOrDefaultAsync(p => p.UserId == actor.Id && p.LessonId == id, ct);
            if (row?.Version != input.Version) return Error("changed");
            if (row is null) { row = new() { UserId = actor.Id, LessonId = id, StartedAt = now }; db.UserLessonProgress.Add(row); }
            row.LastStudiedAt = now;
            row.LastSection = input.LastSection ?? row.LastSection;
            (row.CompletedSections, row.CompletedAt) = ApplySections(row.CompletedSections, row.CompletedAt, Sections(target, kanji, row.CompletedSections, row.CompletedAt is not null), input, now);
            row.Version = Guid.NewGuid();
            return await PersistAsync(View(row), ct);
        }
    }

    public async Task<CurriculumResult> NoteAsync(CurriculumActor actor, Guid id, NoteInput input, CancellationToken ct, bool kanji = false)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var gate = await AuthorizeAsync(actor, Permissions.LearningUse, false, ct);
        if (gate.Error is not null) return gate;
        if (!await PersonalVisibleAsync(id, kanji, ct)) return Error("not_found");
        if (kanji) {
            var saved = await db.UserKanjiLessonNotes.SingleOrDefaultAsync(p => p.UserId == actor.Id && p.KanjiLessonId == id, ct);
            if (saved?.Version != input.Version) return Error("changed");
            var timestamp = new DateTime(DateTime.UtcNow.Ticks / 10 * 10, DateTimeKind.Utc);
            if (saved is null) { saved = new() { UserId = actor.Id, KanjiLessonId = id, CreatedAt = timestamp }; db.UserKanjiLessonNotes.Add(saved); }
            saved.Body = input.Body!; saved.UpdatedAt = timestamp; saved.Version = Guid.NewGuid();
            return await PersistAsync(View(saved), ct);
        }
        var row = await db.UserLessonNotes.SingleOrDefaultAsync(p => p.UserId == actor.Id && p.LessonId == id, ct);
        if (row?.Version != input.Version) return Error("changed");
        var now = new DateTime(DateTime.UtcNow.Ticks / 10 * 10, DateTimeKind.Utc);
        if (row is null) { row = new() { UserId = actor.Id, LessonId = id, CreatedAt = now }; db.UserLessonNotes.Add(row); }
        row.Body = input.Body!;
        row.UpdatedAt = now;
        row.Version = Guid.NewGuid();
        return await PersistAsync(View(row), ct);
    }

    private static ProgressView View(UserLessonProgress p) => new(p.StartedAt, p.LastStudiedAt, p.LastSection, p.CompletedAt, p.Version);
    private static ProgressView View(UserKanjiLessonProgress p) => new(p.StartedAt, p.LastStudiedAt, null, p.CompletedAt, p.Version);
    private static NoteView View(UserKanjiLessonNote n) => new(n.Body, n.CreatedAt, n.UpdatedAt, n.Version);
    private static NoteView View(UserLessonNote n) => new(n.Body, n.CreatedAt, n.UpdatedAt, n.Version);
}
