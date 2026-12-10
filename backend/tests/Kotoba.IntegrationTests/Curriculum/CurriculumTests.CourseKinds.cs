using System.Net;
using System.Net.Http.Json;
using Kotoba.Application.Curriculum;

namespace Kotoba.IntegrationTests.Curriculum;

public sealed partial class CurriculumTests
{
    [Fact]
    public async Task CourseKindsFilterBeforePaginationAndKeepSeparateLifecycles()
    {
        var japanese = await Course(extra: "japanese");
        var kanji = await Course(extra: "kanji", kind: "Kanji");
        Assert.Equal("Japanese", japanese.Kind); Assert.Equal("Kanji", kanji.Kind);
        foreach (var (kind, expected) in new[] { ("Japanese", japanese.Id), ("Kanji", kanji.Id) })
        {
            using var r = await Send("Moderator", "GET", $"/api/admin/courses?query={suffix}&kind={kind}&pageSize=1");
            Assert.Equal(HttpStatusCode.OK, r.StatusCode);
            var p = (await r.Content.ReadFromJsonAsync<CurriculumPage<CourseView>>())!;
            Assert.Equal(1, p.Total); Assert.Equal(expected, Assert.Single(p.Items).Id);
        }
        japanese = await CourseStatus(japanese, "publish");
        kanji = await CourseStatus(kanji, "publish");
        japanese = await CourseStatus(japanese, "unpublish");
        using var visible = await Send("Learner", "GET", $"/api/courses?query={suffix}");
        Assert.Equal(kanji.Id, Assert.Single((await visible.Content.ReadFromJsonAsync<CurriculumPage<CourseView>>())!.Items).Id);
        using var onlyJapanese = await Send("Learner", "GET", $"/api/courses?query={suffix}&kind=Japanese");
        Assert.Empty((await onlyJapanese.Content.ReadFromJsonAsync<CurriculumPage<CourseView>>())!.Items);
    }

    [Fact]
    public async Task CoursesRejectWrongLessonTypesAndKindChanges()
    {
        var japanese = await Course(extra: "japanese"); var kanji = await Course(extra: "kanji", kind: "Kanji");
        using (var r = await Send("Moderator", "POST", $"/api/admin/courses/{japanese.Id}/kanji-lessons", KanjiLessonBody())) await Error(r, 409, "curriculum.course_kind_mismatch");
        using (var r = await Send("Moderator", "POST", $"/api/admin/courses/{kanji.Id}/lessons", LessonBody())) await Error(r, 409, "curriculum.course_kind_mismatch");
        using (var r = await Send("Moderator", "GET", $"/api/admin/courses/{japanese.Id}/kanji-lessons")) await Error(r, 404, "curriculum.not_found");
        using (var r = await Send("Moderator", "GET", $"/api/admin/courses/{kanji.Id}/lessons")) await Error(r, 404, "curriculum.not_found");
        using (var r = await Send("Admin", "PUT", $"/api/admin/courses/{japanese.Id}", CourseBody(japanese.Version, extra: "japanese", kind: "Kanji"))) await Error(r, 409, "curriculum.course_kind_locked");
        using (var r = await Send("Admin", "PUT", $"/api/admin/courses/{kanji.Id}", CourseBody(kanji.Version, extra: "kanji"))) await Error(r, 409, "curriculum.course_kind_locked");
        _ = await Lesson(japanese.Id); _ = await CreateKanjiLesson(kanji.Id);
    }

    [Fact]
    public async Task MissingKindKeepsLegacyJapaneseCreatesAndPreservesExistingKanjiUpdates()
    {
        using (var r = await Send("Admin", "POST", "/api/admin/courses", new { slug = $"legacy-{suffix}", title = "Khóa cũ", jlptLevel = "N5", sortOrder = 0 }))
        { Assert.Equal(HttpStatusCode.Created, r.StatusCode); Assert.Equal("Japanese", (await r.Content.ReadFromJsonAsync<CourseView>())!.Kind); }
        var kanji = await Course(kind: "Kanji");
        using var update = await Send("Admin", "PUT", $"/api/admin/courses/{kanji.Id}", new { kanji.Version, kanji.Slug, kanji.SortOrder, kanji.JlptLevel, title = "Khóa kanji đã sửa" });
        Assert.Equal(HttpStatusCode.OK, update.StatusCode); Assert.Equal("Kanji", (await update.Content.ReadFromJsonAsync<CourseView>())!.Kind);
    }

    [Theory]
    [InlineData("Both")]
    [InlineData("")]
    [InlineData("kanji")]
    public async Task UnknownCourseKindsAreRejected(string kind)
    {
        using var write = await Send("Admin", "POST", "/api/admin/courses", CourseBody(kind: kind));
        await Error(write, 400, "validation_failed");
        using var read = await Send("Moderator", "GET", $"/api/admin/courses?kind={Uri.EscapeDataString(kind)}");
        // Empty query values bind to null in MVC, meaning no filter.
        if (kind.Length > 0) await Error(read, 400, "validation_failed");
        else Assert.Equal(HttpStatusCode.OK, read.StatusCode);
    }
}
