using Kotoba.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Kotoba.Api.Controllers;

[ApiController, Route("api/jlpt")]
public sealed class JlptController(KotobaDbContext db) : ControllerBase
{
    public sealed record JlptLevelSummary(
        string Level,
        int VocabCount,
        int KanjiCount,
        int GrammarCount,
        Guid? CourseId,
        Guid? KanjiCourseId
    );

    [AllowAnonymous, HttpGet]
    public async Task<IActionResult> Summary(CancellationToken ct)
    {
        var levels = new[] { "N5", "N4", "N3", "N2", "N1" };
        var courses = await db.Courses.AsNoTracking()
            .Where(c => c.Status == Domain.Curriculum.ContentStatus.Published && c.ArchivedAt == null
                && levels.Contains(c.JlptLevel))
            .ToArrayAsync(ct);

        var result = new List<JlptLevelSummary>(5);
        foreach (var level in levels)
        {
            var jpCourse = courses.FirstOrDefault(c => c.JlptLevel == level && c.Kind == Domain.Curriculum.CourseKind.Japanese);
            var kanjiCourse = courses.FirstOrDefault(c => c.JlptLevel == level && c.Kind == Domain.Curriculum.CourseKind.Kanji);

            result.Add(new JlptLevelSummary(
                level,
                VocabCount: await db.VocabularyEntries.CountAsync(v => v.JlptLevel == level && v.ArchivedAt == null, ct),
                KanjiCount: await db.KanjiCharacters.CountAsync(k => k.JlptLevel == level && k.ArchivedAt == null, ct),
                GrammarCount: jpCourse is not null
                    ? await db.GrammarPoints.CountAsync(g =>
                        db.Lessons.Any(l => l.Id == g.LessonId && l.CourseId == jpCourse.Id), ct)
                    : 0,
                jpCourse?.Id,
                kanjiCourse?.Id
            ));
        }

        return Ok(result);
    }
}