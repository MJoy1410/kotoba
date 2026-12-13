using Kotoba.Application.Authorization;
using Kotoba.Application.Curriculum;
using Kotoba.Application.Learning;
using Kotoba.Domain.Curriculum;
using Microsoft.EntityFrameworkCore;

namespace Kotoba.Infrastructure.Curriculum;

public sealed partial class CurriculumStore
{
    private sealed record SectionTarget(Guid Id, Guid CourseId, bool First, bool Second, bool Third, bool Fourth);
    private async Task<SectionTarget[]> SectionTargetsAsync(Guid? courseId, Guid? lessonId, bool kanji, CancellationToken ct)
    {
        if (kanji)
            return await (from l in db.KanjiLessons join c in db.Courses on l.CourseId equals c.Id
                where (!courseId.HasValue || c.Id == courseId) && (!lessonId.HasValue || l.Id == lessonId)
                    && c.Status == ContentStatus.Published && c.ArchivedAt == null && l.Status == ContentStatus.Published && l.ArchivedAt == null
                select new SectionTarget(l.Id, c.Id,
                    db.KanjiLessonItems.Any(x => x.KanjiLessonId == l.Id),
                    db.KanjiLessonVocabulary.Any(x => x.KanjiLessonId == l.Id),
                    db.KanjiLessonExamples.Any(x => x.KanjiLessonId == l.Id),
                    db.DocumentAttachments.Any(x => x.KanjiLessonId == l.Id))).ToArrayAsync(ct);
        return await (from l in db.Lessons join c in db.Courses on l.CourseId equals c.Id
            where (!courseId.HasValue || c.Id == courseId) && (!lessonId.HasValue || l.Id == lessonId)
                && c.Status == ContentStatus.Published && c.ArchivedAt == null && l.Status == ContentStatus.Published && l.ArchivedAt == null
            select new SectionTarget(l.Id, c.Id,
                db.LessonVocabulary.Any(x => x.LessonId == l.Id), db.GrammarPoints.Any(x => x.LessonId == l.Id),
                db.DocumentAttachments.Any(x => x.LessonId == l.Id), db.LessonAudioTracks.Any(x => x.LessonId == l.Id))).ToArrayAsync(ct);
    }
    private static LearningSectionView[] Sections(SectionTarget target, bool kanji, string[] done, bool complete)
    {
        var definitions = kanji
            ? new[] { ("characters", "Chữ kanji", target.First), ("compounds", "Từ ghép", target.Second), ("examples", "Ví dụ", target.Third), ("reading", "Đọc tài liệu PDF", target.Fourth) }
            : new[] { ("words", "Từ vựng", target.First), ("grammar", "Ngữ pháp", target.Second), ("reading", "Đọc tài liệu PDF", target.Third), ("listening", "Luyện nghe", target.Fourth) };
        var available = definitions.Where(d => d.Item3).Select(d => new LearningSectionView(d.Item1, d.Item2, complete || done.Contains(d.Item1))).ToArray();
        return available.Length > 0 ? available : [new("content", "Nội dung bài học", complete || done.Contains("content"))];
    }
    private static decimal Fraction(LearningSectionView[] sections) => (decimal)sections.Count(s => s.Completed) / sections.Length;

    public async Task<CurriculumResult> CourseProgressAsync(CurriculumActor actor, Guid courseId, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var gate = await AuthorizeAsync(actor, Permissions.LearningUse, false, ct);
        if (gate.Error is not null) return gate;
        var course = await db.Courses.AsNoTracking().SingleOrDefaultAsync(c => c.Id == courseId && c.Status == ContentStatus.Published && c.ArchivedAt == null, ct);
        if (course is null) return Error("not_found");
        var view = await CoursePercentageAsync(actor.Id, course.Id, course.Kind == CourseKind.Kanji, ct);
        await tx.CommitAsync(ct);
        return new(view);
    }
    private async Task<CourseProgressView> CoursePercentageAsync(Guid userId, Guid courseId, bool kanji, CancellationToken ct)
    {
        var targets = await SectionTargetsAsync(courseId, null, kanji, ct);
        var ids = targets.Select(t => t.Id).ToArray();
        var progress = kanji
            ? await db.UserKanjiLessonProgress.AsNoTracking().Where(p => p.UserId == userId && ids.Contains(p.KanjiLessonId)).Select(p => new { Id = p.KanjiLessonId, p.CompletedSections, p.CompletedAt }).ToArrayAsync(ct)
            : await db.UserLessonProgress.AsNoTracking().Where(p => p.UserId == userId && ids.Contains(p.LessonId)).Select(p => new { Id = p.LessonId, p.CompletedSections, p.CompletedAt }).ToArrayAsync(ct);
        var byId = progress.ToDictionary(p => p.Id);
        decimal sum = 0; var completed = 0;
        foreach (var target in targets)
        {
            byId.TryGetValue(target.Id, out var p);
            var sections = Sections(target, kanji, p?.CompletedSections ?? [], p?.CompletedAt is not null);
            sum += Fraction(sections);
            if (sections.All(s => s.Completed)) completed++;
        }
        return new(courseId, targets.Length, completed, targets.Length == 0 ? 0 : Math.Round(100m * sum / targets.Length, 2));
    }
    private static (string[] Done, DateTime? CompletedAt) ApplySections(string[] stored, DateTime? completedAt, LearningSectionView[] available, ProgressInput input, DateTime now)
    {
        if (input.Action == "study") return (stored, completedAt);
        if (input.Action == "complete") return (available.Select(s => s.Key).ToArray(), completedAt ?? now);
        if (input.Action == "reopen") return ([], null);
        var done = available.Where(s => s.Key == input.Section ? input.Completed == true : s.Completed).Select(s => s.Key).ToArray();
        return (done, done.Length == available.Length ? completedAt ?? now : null);
    }
}
