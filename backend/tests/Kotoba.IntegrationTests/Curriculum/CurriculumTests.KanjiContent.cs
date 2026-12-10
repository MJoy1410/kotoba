using System.Net;
using System.Net.Http.Json;
using Kotoba.Application.Curriculum;
using Kotoba.Application.Kanji;

namespace Kotoba.IntegrationTests.Curriculum;

public sealed partial class CurriculumTests
{
    [Fact]
    public async Task KanjiLessonCompoundsBecomeVisibleOnlyThroughPublicationAndProtectSharedWords()
    {
        var course = await CourseStatus(await Course(kind: "Kanji"), "publish");
        var k = await CreateKanji("一"); var word = await KanjiWord("一人", "ひとり");
        var linkedWord = await SetKanjiLinks(word, k.Id);
        var hidden = await KanjiWord("一日", "ついたち");
        _ = await SetKanjiLinks(hidden, k.Id);
        var lesson = (await SetKanjiItems(await CreateKanjiLesson(course.Id), k.Id)).Lesson;
        var content = await SaveKanjiGroup(lesson, k.Id, word.Id);
        using (var r = await Send("Learner", "GET", $"/api/vocabulary/{word.Id}")) Assert.Equal(HttpStatusCode.NotFound, r.StatusCode);
        lesson = await KanjiStatus(content.Lesson, "publish");
        using (var r = await Send("Learner", "GET", $"/api/kanji-lessons/{lesson.Id}"))
        {
            var view = (await r.Content.ReadFromJsonAsync<KanjiLessonContentView>())!;
            var group = Assert.Single(view.Groups!);
            Assert.Equal("ひとり", Assert.Single(group.Vocabulary).Entry.Reading);
            Assert.Equal("一人です。", Assert.Single(group.Examples).SentenceJa);
        }
        using (var r = await Send("Learner", "GET", $"/api/vocabulary/{word.Id}")) Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        using (var r = await Send("Learner", "GET", $"/api/vocabulary/{hidden.Id}")) Assert.Equal(HttpStatusCode.NotFound, r.StatusCode);
        using (var r = await Send("Learner", "GET", $"/api/kanji/{k.Id}/vocabulary")) Assert.Equal(word.Id, Assert.Single((await r.Content.ReadFromJsonAsync<CurriculumPage<VocabularyView>>())!.Items).Id);
        using (var r = await Send("Moderator", "PUT", $"/api/admin/vocabulary/{word.Id}", new VocabularyInput(word.Surface, word.Reading, "Sai", "Từ/cụm từ", "N5", null, [], linkedWord.Version))) await Error(r, 403, "curriculum.forbidden");
        using (var r = await Send("Moderator", "PUT", $"/api/admin/kanji-lessons/{lesson.Id}/content", new KanjiContentInput(lesson.Version, []))) await Error(r, 403, "curriculum.forbidden");
        using (var r = await Send("Admin", "PUT", $"/api/admin/vocabulary/{word.Id}/kanji", new VocabularyKanjiInput(linkedWord.Version, []))) await Error(r, 409, "curriculum.kanji_target");
        course = await CourseStatus(course, "unpublish");
        using (var r = await Send("Learner", "GET", $"/api/vocabulary/{word.Id}")) Assert.Equal(HttpStatusCode.NotFound, r.StatusCode);
        using (var r = await Send("Moderator", "PUT", $"/api/admin/vocabulary/{word.Id}/kanji", new VocabularyKanjiInput(linkedWord.Version, [k.Id]))) await Error(r, 403, "curriculum.forbidden");
    }

    [Fact]
    public async Task KanjiContentRejectsWrongGroupMembershipAndStaleWritesWithoutDestroyingContent()
    {
        var k = await CreateKanji("一"); var wrong = await CreateKanji("二"); var word = await KanjiWord("一人", "ひとり");
        _ = await SetKanjiLinks(word, k.Id);
        var lesson = (await SetKanjiItems(await CreateKanjiLesson((await Course(kind: "Kanji")).Id), k.Id)).Lesson;
        var content = await SaveKanjiGroup(lesson, k.Id, word.Id);
        using (var r = await Send("Moderator", "PUT", $"/api/admin/kanji-lessons/{lesson.Id}/content", GroupBody(content.Lesson.Version, wrong.Id, word.Id))) await Error(r, 409, "curriculum.kanji_target");
        using (var r = await Send("Moderator", "PUT", $"/api/admin/kanji-lessons/{lesson.Id}/content", GroupBody(content.Lesson.Version, k.Id, Guid.NewGuid()))) await Error(r, 409, "curriculum.kanji_target");
        using (var r = await Send("Moderator", "PUT", $"/api/admin/kanji-lessons/{lesson.Id}/content", GroupBody(lesson.Version, k.Id, word.Id))) await Error(r, 409, "curriculum.changed");
        using (var r = await Send("Moderator", "GET", $"/api/admin/kanji-lessons/{lesson.Id}"))
        { var view = (await r.Content.ReadFromJsonAsync<KanjiLessonContentView>())!; Assert.Equal(content.Lesson.Version, view.Lesson.Version); Assert.Single(Assert.Single(view.Groups!).Examples); }
        var requests = await Task.WhenAll(Send("Moderator", "PUT", $"/api/admin/kanji-lessons/{lesson.Id}/content", GroupBody(content.Lesson.Version, k.Id, word.Id)),
            Send("Moderator", "PUT", $"/api/admin/kanji-lessons/{lesson.Id}/content", GroupBody(content.Lesson.Version, k.Id, word.Id)));
        try { Assert.Equal(new[] { 200, 409 }, requests.Select(r => (int)r.StatusCode).Order().ToArray()); }
        finally { foreach (var r in requests) r.Dispose(); }
    }

    [Fact]
    public async Task ReorderingKanjiPreservesExamplesAndRemovingOneOnlyDeletesItsOwnContent()
    {
        var a = await CreateKanji("一"); var b = await CreateKanji("二");
        var wa = await KanjiWord("一人", "ひとり"); var wb = await KanjiWord("二人", "ふたり");
        _ = await SetKanjiLinks(wa, a.Id); _ = await SetKanjiLinks(wb, b.Id);
        var lesson = (await SetKanjiItems(await CreateKanjiLesson((await Course(kind: "Kanji")).Id), a.Id, b.Id)).Lesson;
        using (var r = await Send("Moderator", "PUT", $"/api/admin/kanji-lessons/{lesson.Id}/content", new KanjiContentInput(lesson.Version,
            [GroupBody(lesson.Version, a.Id, wa.Id).Groups![0], GroupBody(lesson.Version, b.Id, wb.Id).Groups![0]])))
        { Assert.Equal(HttpStatusCode.OK, r.StatusCode); lesson = (await r.Content.ReadFromJsonAsync<KanjiLessonContentView>())!.Lesson; }
        var reordered = await SetKanjiItems(lesson, b.Id, a.Id);
        Assert.Equal(2, reordered.Groups!.Length); Assert.All(reordered.Groups!, g => Assert.Single(g.Examples));
        Assert.Equal(new[] { b.Id, a.Id }, reordered.Items.Select(i => i.Entry.Id));
        var remaining = await SetKanjiItems(reordered.Lesson, a.Id);
        Assert.Equal(a.Id, Assert.Single(remaining.Groups!).KanjiId);
        Assert.Equal(wa.Id, Assert.Single(remaining.Groups![0].Vocabulary).Entry.Id);
    }

    [Fact]
    public async Task KanjiOnlyVocabularyEditCannotAddAnnotationsOutsidePublishedLesson()
    {
        var course = await CourseStatus(await Course(kind: "Kanji"), "publish"); var k = await CreateKanji("一");
        var word = await KanjiWord("一", "いち"); var hidden = await KanjiWord("二", "に");
        var linked = await SetKanjiLinks(word, k.Id);
        var content = await SaveKanjiGroup((await SetKanjiItems(await CreateKanjiLesson(course.Id), k.Id)).Lesson, k.Id, word.Id);
        _ = await KanjiStatus(content.Lesson, "publish");
        var examples = new[] { new ExampleInput("二", "に", "Hai", 0, [new("二", null, hidden.Id)]) };
        using var r = await Send("Admin", "PUT", $"/api/admin/vocabulary/{word.Id}", new VocabularyInput("一", "いち", "Một", "Số từ", "N5", null, examples, linked.Version));
        await Error(r, 409, "curriculum.annotation_links_required");
    }

    [Fact]
    public async Task KanjiContentValidationDoesNotAcceptNullRowsDuplicateOrdersOrEmptyExamples()
    {
        var k = await CreateKanji("一"); var lesson = (await SetKanjiItems(await CreateKanjiLesson((await Course(kind: "Kanji")).Id), k.Id)).Lesson;
        var bodies = new[] {
            new KanjiContentInput(lesson.Version, [null!]),
            new KanjiContentInput(lesson.Version, [new(k.Id, [null!], [])]),
            new KanjiContentInput(lesson.Version, [new(k.Id, [], [new("", "かな", "Nghĩa", 0)])]),
            new KanjiContentInput(lesson.Version, [new(k.Id, [], [new("一", "いち", "Một", 0), new("二", "に", "Hai", 0)])]),
            new KanjiContentInput(lesson.Version, [new(k.Id, [], []), new(k.Id, [], [])]) };
        foreach (var body in bodies) { using var r = await Send("Moderator", "PUT", $"/api/admin/kanji-lessons/{lesson.Id}/content", body); await Error(r, 400, "validation_failed"); }
        using var learner = await Send("Learner", "PUT", $"/api/admin/kanji-lessons/{lesson.Id}/content", new KanjiContentInput(lesson.Version, []));
        Assert.Equal(HttpStatusCode.Forbidden, learner.StatusCode);
    }

    [Fact]
    public async Task KanjiPublicationAndLiveReplacementValidateWordExampleLinksAndRollBack()
    {
        var course = await CourseStatus(await Course(kind: "Kanji"), "publish"); var k = await CreateKanji("一");
        var word = await KanjiWord("一人", "ひとり"); var target = await KanjiWord("一日", "ついたち");
        var links = await SetKanjiLinks(word, k.Id); _ = await SetKanjiLinks(target, k.Id);
        using (var r = await Send("Moderator", "PUT", $"/api/admin/vocabulary/{word.Id}", new VocabularyInput(word.Surface, word.Reading, word.MeaningVi, word.PartOfSpeech, "N5", null,
            [new("一日", "ついたち", "Mùng một", 0, [new("一日", null, target.Id)])], links.Version))) Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        var content = await SaveKanjiGroup((await SetKanjiItems(await CreateKanjiLesson(course.Id), k.Id)).Lesson, k.Id, word.Id);
        using (var r = await Send("Moderator", "POST", $"/api/admin/kanji-lessons/{content.Lesson.Id}/publish", new { content.Lesson.Version })) await Error(r, 409, "curriculum.annotation_links_required");
        var full = new KanjiContentInput(content.Lesson.Version, [new(k.Id, [new(word.Id, 0), new(target.Id, 1)], [])]);
        using (var r = await Send("Moderator", "PUT", $"/api/admin/kanji-lessons/{content.Lesson.Id}/content", full))
        { Assert.Equal(HttpStatusCode.OK, r.StatusCode); content = (await r.Content.ReadFromJsonAsync<KanjiLessonContentView>())!; }
        var lesson = await KanjiStatus(content.Lesson, "publish");
        using (var r = await Send("Admin", "PUT", $"/api/admin/kanji-lessons/{lesson.Id}/content", GroupBody(lesson.Version, k.Id, word.Id))) await Error(r, 409, "curriculum.annotation_links_required");
        using var read = await Send("Moderator", "GET", $"/api/admin/kanji-lessons/{lesson.Id}");
        var after = (await read.Content.ReadFromJsonAsync<KanjiLessonContentView>())!;
        Assert.Equal(lesson.Version, after.Lesson.Version); Assert.Equal(2, Assert.Single(after.Groups!).Vocabulary.Length);
    }

    private static KanjiContentInput GroupBody(Guid version, Guid kanjiId, Guid wordId) => new(version,
        [new(kanjiId, [new(wordId, 0, "Kun")], [new("一人です。", "ひとりです。", "Là một người.", 0)])]);
    private async Task<KanjiLessonContentView> SaveKanjiGroup(KanjiLessonView lesson, Guid kanjiId, Guid wordId)
    {
        using var r = await Send("Moderator", "PUT", $"/api/admin/kanji-lessons/{lesson.Id}/content", GroupBody(lesson.Version, kanjiId, wordId));
        Assert.Equal(HttpStatusCode.OK, r.StatusCode); return (await r.Content.ReadFromJsonAsync<KanjiLessonContentView>())!;
    }
}
