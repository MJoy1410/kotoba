using Kotoba.Application.Authorization;
using Kotoba.Domain.Curriculum;
using Kotoba.Infrastructure.OpenJLPT;
using Kotoba.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Kotoba.Api.Controllers;

[ApiController]
[Route("api/jlpt")]
[Authorize(Policy = Permissions.LearningUse)]
public sealed class JlptController(KotobaDbContext db) : ControllerBase
{
    public sealed record JlptLevelSummary(string Level, int VocabCount, int KanjiCount, int GrammarCount, Guid? CourseId, Guid? KanjiCourseId);

    /// <summary>Per-level overview of the published OpenJLPT courses.</summary>
    [HttpGet]
    public async Task<IActionResult> Summary(CancellationToken ct)
    {
        var slugs = JlptLevels.All.SelectMany(l => new[] { OpenJlptSeeder.CourseSlug(l, CourseKind.Japanese), OpenJlptSeeder.CourseSlug(l, CourseKind.Kanji) }).ToArray();
        var courses = await db.Courses.AsNoTracking()
            .Where(c => slugs.Contains(c.Slug) && c.Status == ContentStatus.Published && c.ArchivedAt == null)
            .Select(c => new { c.Id, c.Slug })
            .ToArrayAsync(ct);
        var courseIds = courses.Select(c => c.Id).ToArray();

        var vocab = await (from link in db.LessonVocabulary
                           join lesson in db.Lessons on link.LessonId equals lesson.Id
                           where courseIds.Contains(lesson.CourseId) && lesson.Status == ContentStatus.Published && lesson.ArchivedAt == null
                           group link by lesson.CourseId into g
                           select new { CourseId = g.Key, Count = g.Count() }).ToDictionaryAsync(x => x.CourseId, x => x.Count, ct);
        var grammar = await (from point in db.GrammarPoints
                             join lesson in db.Lessons on point.LessonId equals lesson.Id
                             where courseIds.Contains(lesson.CourseId) && lesson.Status == ContentStatus.Published && lesson.ArchivedAt == null
                             group point by lesson.CourseId into g
                             select new { CourseId = g.Key, Count = g.Count() }).ToDictionaryAsync(x => x.CourseId, x => x.Count, ct);
        var kanji = await (from item in db.KanjiLessonItems
                           join lesson in db.KanjiLessons on item.KanjiLessonId equals lesson.Id
                           where courseIds.Contains(lesson.CourseId) && lesson.Status == ContentStatus.Published && lesson.ArchivedAt == null
                           group item by lesson.CourseId into g
                           select new { CourseId = g.Key, Count = g.Count() }).ToDictionaryAsync(x => x.CourseId, x => x.Count, ct);

        var result = JlptLevels.All.Select(level =>
        {
            var jp = courses.FirstOrDefault(c => c.Slug == OpenJlptSeeder.CourseSlug(level, CourseKind.Japanese))?.Id;
            var kj = courses.FirstOrDefault(c => c.Slug == OpenJlptSeeder.CourseSlug(level, CourseKind.Kanji))?.Id;
            return new JlptLevelSummary(level,
                jp is { } j1 ? vocab.GetValueOrDefault(j1) : 0,
                kj is { } k1 ? kanji.GetValueOrDefault(k1) : 0,
                jp is { } j2 ? grammar.GetValueOrDefault(j2) : 0,
                jp, kj);
        }).ToArray();

        return Ok(result);
    }
}
