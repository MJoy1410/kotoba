using System.Net;
using System.Net.Http.Json;
using Kotoba.Application.Curriculum;
using Kotoba.Application.Learning;

namespace Kotoba.IntegrationTests.Curriculum;

public sealed partial class CurriculumTests
{
    private async Task<CourseProgressView> CoursePercent(Guid id, string role = "Learner")
    {
        using var r = await Send(role, "GET", $"/api/courses/{id}/personal");
        Assert.Equal(HttpStatusCode.OK, r.StatusCode); Assert.True(r.Headers.CacheControl?.NoStore);
        return (await r.Content.ReadFromJsonAsync<CourseProgressView>())!;
    }
    private async Task<ProgressView> CheckSection(Guid id, Guid? version, string section, bool completed, bool kanji = false)
    {
        using var r = await Send("Learner", "PUT", $"/api/{(kanji ? "kanji-lessons" : "lessons")}/{id}/progress", new ProgressInput(version, "section", Section: section, Completed: completed));
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        return (await r.Content.ReadFromJsonAsync<ProgressView>())!;
    }
    [Fact]
    public async Task CoursePercentagesWeightTwentyFiveLessonsAndPartialSectionsWithoutCountingDrafts()
    {
        var c = await CourseStatus(await Course(), "publish");
        Assert.Equal(0, (await CoursePercent(c.Id)).Percent);
        var rows = new List<LessonView>();
        for (var n = 1; n <= 25; n++)
        {
            var lesson = await Lesson(c.Id, n);
            if (n == 1) {
                lesson = (await Link(lesson, (await CreateWord()).Id)).Lesson;
                using var grammar = await Send("Moderator", "POST", $"/api/admin/lessons/{lesson.Id}/grammar", new GrammarInput(lesson.Version, "Mẫu câu", "N1 は N2 です", "Giải thích", 0, []));
                Assert.Equal(HttpStatusCode.OK, grammar.StatusCode);
                lesson = (await grammar.Content.ReadFromJsonAsync<LessonContentView>())!.Lesson;
            }
            rows.Add(await LessonStatus(lesson, "publish", "Moderator"));
        }
        _ = await Lesson(c.Id, 26);
        var first = rows[0];
        var initial = await Personal(first.Id); Assert.Equal(2, initial.Sections.Length); Assert.Equal("words", initial.Sections[0].Key);
        var p = await CheckSection(first.Id, null, "words", true);
        Assert.Null(p.CompletedAt);
        Assert.Equal(50, (await Personal(first.Id)).Percent);
        Assert.Equal(2, (await CoursePercent(c.Id)).Percent);
        Assert.Equal(0, (await CoursePercent(c.Id)).CompletedLessons);
        p = await CheckSection(first.Id, p.Version, "grammar", true);
        Assert.NotNull(p.CompletedAt);
        var summary = await CoursePercent(c.Id);
        Assert.Equal(25, summary.TotalLessons); Assert.Equal(1, summary.CompletedLessons); Assert.Equal(4, summary.Percent);
        var owner = await CoursePercent(c.Id, "Admin"); Assert.Equal(0, owner.Percent); Assert.Equal(0, owner.CompletedLessons);
        using (var r = await Send("Learner", "PUT", $"/api/lessons/{first.Id}/progress", new ProgressInput(null, "section", Section: "words", Completed: false))) await Error(r, 409, "curriculum.changed");
        for (var n = 1; n < rows.Count; n++) _ = await Study(rows[n].Id, null, "complete");
        summary = await CoursePercent(c.Id); Assert.Equal(25, summary.CompletedLessons); Assert.Equal(100, summary.Percent);
        p = await CheckSection(first.Id, p.Version, "words", false); Assert.Null(p.CompletedAt);
        Assert.Equal(98, (await CoursePercent(c.Id)).Percent);
        _ = await LessonStatus(first, "archive", "Admin");
        summary = await CoursePercent(c.Id); Assert.Equal(24, summary.TotalLessons); Assert.Equal(24, summary.CompletedLessons); Assert.Equal(100, summary.Percent);
        c = await CourseStatus(c, "unpublish");
        using var hidden = await Send("Learner", "GET", $"/api/courses/{c.Id}/personal"); Assert.Equal(HttpStatusCode.NotFound, hidden.StatusCode);
    }
    [Fact]
    public async Task KanjiPartialSectionsPersistAndCompleteOnlyAfterAllSectionsAndStayOwnerScoped()
    {
        var c = await CourseStatus(await Course(kind: "Kanji"), "publish");
        var k = await CreateKanji("一"); var word = await KanjiWord("一人", "ひとり");
        _ = await SetKanjiLinks(word, k.Id);
        var l = (await SetKanjiItems(await CreateKanjiLesson(c.Id), k.Id)).Lesson;
        l = (await SaveKanjiGroup(l, k.Id, word.Id)).Lesson;
        l = await KanjiStatus(l, "publish");
        var initial = await Personal(l.Id, kanji: true); Assert.Equal(3, initial.Sections.Length);
        var p = await CheckSection(l.Id, null, "characters", true, true);
        var partial = await Personal(l.Id, kanji: true);
        Assert.Equal(33.33m, partial.Percent); Assert.Null(partial.Progress!.CompletedAt);
        Assert.Equal(33.33m, (await CoursePercent(c.Id)).Percent); Assert.Equal(0, (await CoursePercent(c.Id)).CompletedLessons);
        p = await CheckSection(l.Id, p.Version, "compounds", true, true);
        p = await CheckSection(l.Id, p.Version, "examples", true, true); Assert.NotNull(p.CompletedAt);
        Assert.Equal(100, (await CoursePercent(c.Id)).Percent);
        Assert.Equal(0, (await Personal(l.Id, "Admin", true)).Percent);
        p = await Study(l.Id, p.Version, "reopen", null, true);
        Assert.Equal(0, (await Personal(l.Id, kanji: true)).Percent);
        using (var r = await Send("Learner", "PUT", $"/api/kanji-lessons/{l.Id}/progress", new ProgressInput(p.Version, "section", Section: "listening", Completed: true))) Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        Assert.Equal(p.Version, (await Personal(l.Id, kanji: true)).Progress!.Version);
        using (var r = await Send("Learner", "PUT", $"/api/kanji-lessons/{l.Id}/progress", new ProgressInput(p.Version, "section", Section: "characters"))) Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
    }
}
