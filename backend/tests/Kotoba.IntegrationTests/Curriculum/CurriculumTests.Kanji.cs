using System.Net;
using System.Net.Http.Json;
using Kotoba.Application.Curriculum;
using Kotoba.Application.Kanji;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Kotoba.IntegrationTests.Curriculum;

public sealed partial class CurriculumTests
{
    private readonly List<Guid> kanjiCreated = [];

    [Theory]
    [InlineData(null, "/api/admin/kanji", 401)]
    [InlineData("Learner", "/api/admin/kanji", 403)]
    [InlineData("Moderator", "/api/admin/kanji", 200)]
    [InlineData(null, "/api/kanji/00000000-0000-0000-0000-000000000001", 401)]
    public async Task KanjiAuthorizationAndNoStore(string? role, string path, int expected)
    {
        using var r = await Send(role, "GET", path);
        Assert.Equal(expected, (int)r.StatusCode); Assert.True(r.Headers.CacheControl?.NoStore);
    }

    [Fact]
    public async Task KanjiLifecycleIsIndependentAndBidirectionalWithoutLeakingDrafts()
    {
        var course = await CourseStatus(await Course(kind: "Kanji"), "publish");
        var k = await CreateKanji("私"); var second = await CreateKanji("日");
        var word = await CreateWord(); var hidden = await KanjiWord("私立", "しりつ"); var kana = await KanjiWord("こんにちは", "こんにちは");
        var links = await SetKanjiLinks(word, k.Id);
        _ = await SetKanjiLinks(hidden, k.Id);
        using (var r = await Send("Moderator", "PUT", $"/api/admin/vocabulary/{kana.Id}/kanji", new VocabularyKanjiInput(kana.Version, [k.Id])))
            await Error(r, 409, "curriculum.kanji_target");
        var japanese = await CourseStatus(await Course(extra: "japanese"), "publish");
        var regular = await Link(await Lesson(japanese.Id), word.Id, kana.Id);
        _ = await LessonStatus(regular.Lesson, "publish", "Moderator");
        using (var r = await Send("Learner", "GET", $"/api/vocabulary/{word.Id}/kanji")) Assert.Empty((await r.Content.ReadFromJsonAsync<VocabularyKanjiView>())!.Items);
        var lesson = await CreateKanjiLesson(course.Id, 25);
        using (var r = await Send("Learner", "GET", $"/api/kanji-lessons/{lesson.Id}")) Assert.Equal(HttpStatusCode.NotFound, r.StatusCode);
        lesson = (await SetKanjiItems(lesson, second.Id, k.Id)).Lesson;
        lesson = await KanjiStatus(lesson, "publish");
        using (var r = await Send("Learner", "GET", $"/api/kanji-lessons/{lesson.Id}"))
        {
            Assert.Equal(HttpStatusCode.OK, r.StatusCode);
            Assert.Equal(new[] { second.Id, k.Id }, (await r.Content.ReadFromJsonAsync<KanjiLessonContentView>())!.Items.Select(i => i.Entry.Id));
        }
        using (var r = await Send("Learner", "GET", $"/api/vocabulary/{word.Id}/kanji")) Assert.Equal(k.Id, Assert.Single((await r.Content.ReadFromJsonAsync<VocabularyKanjiView>())!.Items).Id);
        using (var r = await Send("Learner", "GET", $"/api/kanji/{k.Id}/vocabulary")) Assert.Equal(word.Id, Assert.Single((await r.Content.ReadFromJsonAsync<CurriculumPage<VocabularyView>>())!.Items).Id);
        using (var r = await Send("Learner", "GET", $"/api/vocabulary/{kana.Id}/kanji")) Assert.Empty((await r.Content.ReadFromJsonAsync<VocabularyKanjiView>())!.Items);
        using (var r = await Send("Learner", "GET", $"/api/courses/{course.Id}/kanji-lessons")) Assert.Equal(lesson.Id, Assert.Single((await r.Content.ReadFromJsonAsync<CurriculumPage<KanjiLessonView>>())!.Items).Id);
        course = await CourseStatus(course, "unpublish");
        using (var r = await Send("Learner", "GET", $"/api/kanji/{k.Id}")) Assert.Equal(HttpStatusCode.NotFound, r.StatusCode);
        using (var r = await Send("Moderator", "PUT", $"/api/admin/kanji/{k.Id}", KanjiBody(k.Character, k.Version))) await Error(r, 403, "curriculum.forbidden");
        using (var r = await Send("Moderator", "PUT", $"/api/admin/vocabulary/{word.Id}/kanji", new VocabularyKanjiInput(links.Version, []))) await Error(r, 403, "curriculum.forbidden");
    }

    [Fact]
    public async Task KanjiPublicationRequiresCourseItemsAndAdminForPublishedEdits()
    {
        var course = await Course(kind: "Kanji"); var k = await CreateKanji("月"); var lesson = await CreateKanjiLesson(course.Id);
        using (var r = await Send("Moderator", "POST", $"/api/admin/kanji-lessons/{lesson.Id}/publish", new { lesson.Version })) await Error(r, 409, "curriculum.course_unavailable");
        course = await CourseStatus(course, "publish");
        using (var r = await Send("Moderator", "POST", $"/api/admin/kanji-lessons/{lesson.Id}/publish", new { lesson.Version })) await Error(r, 409, "curriculum.kanji_items_required");
        lesson = (await SetKanjiItems(lesson, k.Id)).Lesson;
        lesson = await KanjiStatus(lesson, "publish");
        using (var r = await Send("Moderator", "PUT", $"/api/admin/kanji-lessons/{lesson.Id}", KanjiLessonBody(lesson.Version))) await Error(r, 403, "curriculum.forbidden");
        using (var r = await Send("Moderator", "POST", $"/api/admin/kanji-lessons/{lesson.Id}/unpublish", new { lesson.Version })) await Error(r, 403, "curriculum.forbidden");
        using (var r = await Send("Admin", "PUT", $"/api/admin/kanji-lessons/{lesson.Id}/items", new KanjiItemsInput(lesson.Version, []))) await Error(r, 409, "curriculum.kanji_items_required");
        using (var r = await Send("Admin", "POST", $"/api/admin/kanji/{k.Id}/archive", new { k.Version })) await Error(r, 409, "curriculum.kanji_in_use");
        using (var r = await Send("Admin", "PUT", $"/api/admin/kanji/{k.Id}", KanjiBody(k.Character, k.Version))) Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        lesson = await KanjiStatus(lesson, "unpublish", "Admin");
        using (var r = await Send("Learner", "GET", $"/api/kanji/{k.Id}")) Assert.Equal(HttpStatusCode.NotFound, r.StatusCode);
    }

    [Fact]
    public async Task KanjiMembershipRejectsWrongCharactersAndSurfaceChangesAndRollsBack()
    {
        var k = await CreateKanji("私"); var wrong = await CreateKanji("木"); var word = await CreateWord();
        var links = await SetKanjiLinks(word, k.Id);
        using (var r = await Send("Moderator", "PUT", $"/api/admin/vocabulary/{word.Id}/kanji", new VocabularyKanjiInput(links.Version, [wrong.Id]))) await Error(r, 409, "curriculum.kanji_target");
        using (var r = await Send("Admin", "PUT", $"/api/admin/vocabulary/{word.Id}", Word(links.Version) with { Surface = "わたし" })) await Error(r, 409, "curriculum.kanji_target");
        using (var r = await Send("Admin", "PUT", $"/api/admin/kanji/{k.Id}", KanjiBody("人", k.Version))) await Error(r, 409, "curriculum.kanji_target");
        using (var r = await Send("Moderator", "GET", $"/api/admin/vocabulary/{word.Id}/kanji"))
        { var view = (await r.Content.ReadFromJsonAsync<VocabularyKanjiView>())!; Assert.Equal(links.Version, view.Version); Assert.Equal(k.Id, Assert.Single(view.Items).Id); }
    }

    [Fact]
    public async Task KanjiRejectsStaleConcurrentLinksAndDuplicateCharacter()
    {
        var k = await CreateKanji("私"); var word = await CreateWord();
        using (var r = await Send("Moderator", "POST", "/api/admin/kanji", KanjiBody("私"))) await Error(r, 409, "curriculum.character_in_use");
        var responses = await Task.WhenAll(Send("Moderator", "PUT", $"/api/admin/vocabulary/{word.Id}/kanji", new VocabularyKanjiInput(word.Version, [k.Id])),
            Send("Moderator", "PUT", $"/api/admin/vocabulary/{word.Id}/kanji", new VocabularyKanjiInput(word.Version, [])));
        try { Assert.Equal(new[] { 200, 409 }, responses.Select(r => (int)r.StatusCode).Order().ToArray()); }
        finally { foreach (var r in responses) r.Dispose(); }
    }

    [Theory]
    [InlineData("")]
    [InlineData("あ")]
    [InlineData("日本")]
    [InlineData("😀")]
    public async Task KanjiRejectsNonSingleHanCharacters(string text)
    {
        using var r = await Send("Moderator", "POST", "/api/admin/kanji", KanjiBody(text));
        await Error(r, 400, "validation_failed");
    }

    [Fact]
    public async Task KanjiValidatesReadingsAndDuplicatesAndSupportsSupplementaryHan()
    {
        foreach (var input in new[] { KanjiBody("日") with { OnReadings = null }, KanjiBody("日") with { KunReadings = ["ひ", "ひ"] },
            KanjiBody("日") with { StrokeCount = 0 }, KanjiBody("日") with { OnReadings = [null!] } })
        { using var r = await Send("Moderator", "POST", "/api/admin/kanji", input); await Error(r, 400, "validation_failed"); }
        var k = await CreateKanji("𠮷"); Assert.Equal("𠮷", k.Character);
        var course = await Course(kind: "Kanji"); var lesson = await CreateKanjiLesson(course.Id);
        using (var r = await Send("Moderator", "PUT", $"/api/admin/kanji-lessons/{lesson.Id}/items", new KanjiItemsInput(lesson.Version, [new(k.Id, 0), new(k.Id, 1)]))) await Error(r, 400, "validation_failed");
        using (var r = await Send("Moderator", "PUT", $"/api/admin/kanji-lessons/{lesson.Id}/items", new KanjiItemsInput(lesson.Version, [null!]))) await Error(r, 400, "validation_failed");
        using (var r = await Send("Moderator", "PUT", $"/api/admin/kanji-lessons/{lesson.Id}/items", new KanjiItemsInput(lesson.Version, [new(Guid.NewGuid(), 0)]))) await Error(r, 409, "curriculum.kanji_target");
        using (var r = await Send("Moderator", "PUT", $"/api/admin/kanji-lessons/{lesson.Id}/items", new KanjiItemsInput(lesson.Version, [new(k.Id, 0)]))) Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        using (var r = await Send("Admin", "PUT", $"/api/admin/courses/{course.Id}", new { course.Version, course.Slug, course.Title, course.SortOrder, jlptLevel = "N4" })) await Error(r, 409, "curriculum.level_mismatch");
    }

    [Fact]
    public async Task KanjiLevelAndArchiveAreValidatedAtPublication()
    {
        var course = await CourseStatus(await Course(kind: "Kanji"), "publish"); var lesson = await CreateKanjiLesson(course.Id); var k = await CreateKanji("水");
        using (var r = await Send("Moderator", "PUT", $"/api/admin/kanji/{k.Id}", KanjiBody("水", k.Version) with { JlptLevel = "N4" })) k = (await r.Content.ReadFromJsonAsync<KanjiView>())!;
        using (var r = await Send("Moderator", "PUT", $"/api/admin/kanji-lessons/{lesson.Id}/items", new KanjiItemsInput(lesson.Version, [new(k.Id, 0)]))) await Error(r, 409, "curriculum.level_mismatch");
        using (var r = await Send("Admin", "PUT", $"/api/admin/kanji/{k.Id}", KanjiBody("水", k.Version))) k = (await r.Content.ReadFromJsonAsync<KanjiView>())!;
        lesson = (await SetKanjiItems(lesson, k.Id)).Lesson;
        using (var r = await Send("Admin", "POST", $"/api/admin/kanji/{k.Id}/archive", new { k.Version })) Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        using (var r = await Send("Moderator", "POST", $"/api/admin/kanji-lessons/{lesson.Id}/publish", new { lesson.Version })) await Error(r, 409, "curriculum.kanji_target");
    }

    private static KanjiInput KanjiBody(string character, Guid? version = null) => new(character, "Hán Việt", "Nghĩa đã nhập", ["オン"], ["くん"], 4, null, "N5", version);
    private static KanjiLessonInput KanjiLessonBody(Guid? version = null, int order = 0) => new($"kanji-{order}", "Bài kanji riêng", "Mô tả", order, version);
    private async Task<KanjiView> CreateKanji(string character)
    {
        using var r = await Send("Moderator", "POST", "/api/admin/kanji", KanjiBody(character));
        Assert.Equal(HttpStatusCode.Created, r.StatusCode); var k = (await r.Content.ReadFromJsonAsync<KanjiView>())!; kanjiCreated.Add(k.Id); return k;
    }
    private async Task<VocabularyView> KanjiWord(string surface, string reading)
    {
        using var r = await Send("Moderator", "POST", "/api/admin/vocabulary", new VocabularyInput(surface, reading, "Nghĩa", "Danh từ", "N5", null, []));
        Assert.Equal(HttpStatusCode.Created, r.StatusCode); var w = (await r.Content.ReadFromJsonAsync<VocabularyView>())!; vocabularyCreated.Add(w.Id); return w;
    }
    private async Task<KanjiLessonView> CreateKanjiLesson(Guid courseId, int order = 0)
    {
        using var r = await Send("Moderator", "POST", $"/api/admin/courses/{courseId}/kanji-lessons", KanjiLessonBody(order: order));
        Assert.Equal(HttpStatusCode.Created, r.StatusCode); return (await r.Content.ReadFromJsonAsync<KanjiLessonView>())!;
    }
    private async Task<KanjiLessonContentView> SetKanjiItems(KanjiLessonView lesson, params Guid[] ids)
    {
        using var r = await Send("Moderator", "PUT", $"/api/admin/kanji-lessons/{lesson.Id}/items", new KanjiItemsInput(lesson.Version, ids.Select((id, i) => new KanjiItemInput(id, i)).ToArray()));
        Assert.Equal(HttpStatusCode.OK, r.StatusCode); return (await r.Content.ReadFromJsonAsync<KanjiLessonContentView>())!;
    }
    private async Task<KanjiLessonView> KanjiStatus(KanjiLessonView lesson, string action, string role = "Moderator")
    {
        using var r = await Send(role, "POST", $"/api/admin/kanji-lessons/{lesson.Id}/{action}", new { lesson.Version });
        Assert.Equal(HttpStatusCode.OK, r.StatusCode); return (await r.Content.ReadFromJsonAsync<KanjiLessonView>())!;
    }
    private async Task<VocabularyKanjiView> SetKanjiLinks(VocabularyView word, params Guid[] ids)
    {
        using var r = await Send("Moderator", "PUT", $"/api/admin/vocabulary/{word.Id}/kanji", new VocabularyKanjiInput(word.Version, ids));
        Assert.Equal(HttpStatusCode.OK, r.StatusCode); return (await r.Content.ReadFromJsonAsync<VocabularyKanjiView>())!;
    }
}
