using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Kotoba.Application.Curriculum;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Kotoba.IntegrationTests.Curriculum;

public sealed partial class CurriculumTests
{
    private readonly List<Guid> vocabularyCreated = [];
    private VocabularyInput Word(Guid? version = null, Guid? target = null) => new("私", "わたし", $"Tôi {suffix}", "Đại từ", "N5", "Nguồn: lesson-01.md, mục 3.1; ví dụ mục 4.1.", SourceExamples(target), version);
    private static ExampleInput[] SourceExamples(Guid? target = null) => [new("私は会社員です。", "わたしはかいしゃいんです。", "Tôi là nhân viên công ty.", 0,
        [new("私", "わたし", target), new("は"), new("会社員", "かいしゃいん"), new("です。")])];

    [Theory]
    [InlineData(null, 401)]
    [InlineData("Learner", 403)]
    [InlineData("Moderator", 200)]
    [InlineData("Admin", 200)]
    public async Task VocabularyEditorialAccess(string? role, int expected)
    {
        using var r = await Send(role, "GET", "/api/admin/vocabulary");
        Assert.Equal(expected, (int)r.StatusCode); Assert.True(r.Headers.CacheControl?.NoStore);
    }
    [Fact]
    public async Task EntryCanBeReusedAndLearnerReadsOnlyAfterPublication()
    {
        var course = await CourseStatus(await Course(), "publish");
        var one = await Lesson(course.Id); var two = await Lesson(course.Id, 2);
        var word = await CreateWord();
        var content = await Link(one, word.Id);
        _ = await Link(two, word.Id);
        using (var hidden = await Send("Learner", "GET", $"/api/vocabulary/{word.Id}")) Assert.Equal(HttpStatusCode.NotFound, hidden.StatusCode);
        var published = await LessonStatus(content.Lesson, "publish", "Moderator");
        using var read = await Send("Learner", "GET", $"/api/lessons/{one.Id}/content");
        Assert.Equal(HttpStatusCode.OK, read.StatusCode);
        var visible = (await read.Content.ReadFromJsonAsync<LessonContentView>())!;
        Assert.Equal(word.Id, Assert.Single(visible.Vocabulary).Entry.Id);
        Assert.Equal("私は会社員です。", visible.Vocabulary[0].Entry.Examples[0].SentenceJa);
        Assert.Equal("私は会社員です。", string.Concat(visible.Vocabulary[0].Entry.Examples[0].Segments.Select(s => s.Text)));
        using var detail = await Send("Learner", "GET", $"/api/vocabulary/{word.Id}");
        Assert.Equal(HttpStatusCode.OK, detail.StatusCode);
        using var draft = await Send("Learner", "GET", $"/api/lessons/{two.Id}/content");
        Assert.Equal(HttpStatusCode.NotFound, draft.StatusCode);
        _ = await LessonStatus(published, "unpublish", "Admin");
        using var gone = await Send("Learner", "GET", $"/api/vocabulary/{word.Id}");
        Assert.Equal(HttpStatusCode.NotFound, gone.StatusCode);
    }
    [Fact]
    public async Task SharedPublishedEntryCannotBeModifiedViaAnotherDraft()
    {
        var course = await CourseStatus(await Course(), "publish");
        var first = await Lesson(course.Id); var other = await Lesson(course.Id, 2); var word = await CreateWord();
        var content = await Link(first, word.Id); _ = await Link(other, word.Id);
        _ = await LessonStatus(content.Lesson, "publish", "Moderator");
        using var denied = await Send("Moderator", "PUT", $"/api/admin/vocabulary/{word.Id}", Word(word.Version));
        await Error(denied, 403, "curriculum.forbidden");
        _ = await CourseStatus(course, "unpublish");
        using var stillDenied = await Send("Moderator", "PUT", $"/api/admin/vocabulary/{word.Id}", Word(word.Version));
        await Error(stillDenied, 403, "curriculum.forbidden");
        using var admin = await Send("Admin", "PUT", $"/api/admin/vocabulary/{word.Id}", Word(word.Version) with { MeaningVi = "Tôi (ngôi thứ nhất)" });
        Assert.Equal(HttpStatusCode.OK, admin.StatusCode);
        Assert.NotEqual(word.Version, (await admin.Content.ReadFromJsonAsync<VocabularyView>())!.Version);
    }
    [Fact]
    public async Task GrammarAnnotationRequiresLinkedTargetAndUnlinkRollbackPreservesVersion()
    {
        var course = await CourseStatus(await Course(), "publish");
        var lesson = await Lesson(course.Id); var word = await CreateWord();
        var grammar = new GrammarInput(lesson.Version, "N1 là N2", "N1 は N2 です。", "Trợ từ は đọc là わ.", 0, SourceExamples(word.Id));
        using var saved = await Send("Moderator", "POST", $"/api/admin/lessons/{lesson.Id}/grammar", grammar);
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        var content = (await saved.Content.ReadFromJsonAsync<LessonContentView>())!;
        Assert.NotEqual(lesson.Version, content.Lesson.Version);
        using var badPublish = await Send("Moderator", "POST", $"/api/admin/lessons/{lesson.Id}/publish", new { content.Lesson.Version });
        await Error(badPublish, 409, "curriculum.annotation_links_required");
        content = await Link(content.Lesson, word.Id);
        var published = await LessonStatus(content.Lesson, "publish", "Moderator");
        using var unlink = await Send("Admin", "PUT", $"/api/admin/lessons/{lesson.Id}/vocabulary", new VocabularyLinksInput(published.Version, []));
        await Error(unlink, 409, "curriculum.annotation_links_required");
        using var current = await Send("Admin", "GET", $"/api/admin/lessons/{lesson.Id}/content");
        var unchanged = (await current.Content.ReadFromJsonAsync<LessonContentView>())!;
        Assert.Equal(published.Version, unchanged.Lesson.Version); Assert.Single(unchanged.Vocabulary);
        using var learner = await Send("Learner", "GET", $"/api/lessons/{lesson.Id}/content");
        Assert.Equal(word.Id, (await learner.Content.ReadFromJsonAsync<LessonContentView>())!.Grammar[0].Examples[0].Segments[0].VocabularyId);
    }
    [Fact]
    public async Task WrongTargetAndChangedSentenceAreRejectedWithoutPartialWrites()
    {
        var word = await CreateWord();
        using var target = await Send("Moderator", "POST", "/api/admin/vocabulary", Word(target: Guid.NewGuid()));
        await Error(target, 409, "curriculum.annotation_target");
        var broken = SourceExamples(word.Id); broken[0] = broken[0] with { SentenceJa = "あなたは会社員です。" };
        using var mismatch = await Send("Moderator", "PUT", $"/api/admin/vocabulary/{word.Id}", Word(word.Version) with { Examples = broken });
        await Error(mismatch, 400, "validation_failed");
        using var wrongSurface = await Send("Moderator", "PUT", $"/api/admin/vocabulary/{word.Id}", Word(word.Version) with {
            Examples = [new("会社員です。", "かいしゃいんです。", "Là nhân viên công ty.", 0, [new("会社員", VocabularyId: word.Id), new("です。")])] });
        await Error(wrongSurface, 409, "curriculum.annotation_target");
        using var check = await Send("Moderator", "GET", $"/api/admin/vocabulary/{word.Id}");
        Assert.Equal(word.Version, (await check.Content.ReadFromJsonAsync<VocabularyView>())!.Version);
    }
    [Fact]
    public async Task GrammarChangesAndRemovalUseLessonVersionAndRespectPublishedPermission()
    {
        var course = await CourseStatus(await Course(), "publish"); var lesson = await Lesson(course.Id);
        var body = new GrammarInput(lesson.Version, "N1 là N2", "N1 は N2 です。", "Giới thiệu nghề nghiệp.", 0, SourceExamples());
        using var created = await Send("Moderator", "POST", $"/api/admin/lessons/{lesson.Id}/grammar", body);
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        var content = (await created.Content.ReadFromJsonAsync<LessonContentView>())!;
        var id = content.Grammar[0].Id;
        using var stale = await Send("Moderator", "PUT", $"/api/admin/grammar/{id}", body);
        await Error(stale, 409, "curriculum.changed");
        using var edited = await Send("Moderator", "PUT", $"/api/admin/grammar/{id}", body with { Version = content.Lesson.Version, Title = "Mẫu khẳng định" });
        Assert.Equal(HttpStatusCode.OK, edited.StatusCode);
        content = (await edited.Content.ReadFromJsonAsync<LessonContentView>())!;
        var published = await LessonStatus(content.Lesson, "publish", "Moderator");
        using var denied = await Send("Moderator", "POST", $"/api/admin/grammar/{id}/remove", new { published.Version });
        await Error(denied, 403, "curriculum.forbidden");
        using var removed = await Send("Admin", "POST", $"/api/admin/grammar/{id}/remove", new { published.Version });
        Assert.Equal(HttpStatusCode.OK, removed.StatusCode); Assert.Empty((await removed.Content.ReadFromJsonAsync<LessonContentView>())!.Grammar);
    }
    [Fact]
    public async Task DuplicateGrammarOrderRollsBackAndVocabularyHomographsRemainValid()
    {
        var lesson = await Lesson((await Course()).Id);
        var body = new GrammarInput(lesson.Version, "N1 là N2", "N1 は N2 です。", "Giải thích", 0, SourceExamples());
        using var first = await Send("Moderator", "POST", $"/api/admin/lessons/{lesson.Id}/grammar", body);
        var content = (await first.Content.ReadFromJsonAsync<LessonContentView>())!;
        using var duplicate = await Send("Moderator", "POST", $"/api/admin/lessons/{lesson.Id}/grammar", body with { Version = content.Lesson.Version });
        await Error(duplicate, 409, "curriculum.order_in_use");
        _ = await CreateWord(); _ = await CreateWord();
        using var list = await Send("Moderator", "GET", $"/api/admin/vocabulary?query={suffix}&pageSize=1");
        var page = (await list.Content.ReadFromJsonAsync<CurriculumPage<VocabularyView>>())!;
        Assert.Equal(2, page.Total); Assert.Single(page.Items);
        using var current = await Send("Moderator", "GET", $"/api/admin/lessons/{lesson.Id}/content");
        Assert.Equal(content.Lesson.Version, (await current.Content.ReadFromJsonAsync<LessonContentView>())!.Lesson.Version);
    }
    [Fact]
    public async Task ConcurrentEntryUpdatesReturnOneConflict()
    {
        var word = await CreateWord();
        var responses = await Task.WhenAll(Send("Moderator", "PUT", $"/api/admin/vocabulary/{word.Id}", Word(word.Version) with { MeaningVi = "Tôi A" }),
            Send("Moderator", "PUT", $"/api/admin/vocabulary/{word.Id}", Word(word.Version) with { MeaningVi = "Tôi B" }));
        try { Assert.Equal(new[] { 200, 409 }, responses.Select(r => (int)r.StatusCode).Order().ToArray()); }
        finally { foreach (var r in responses) r.Dispose(); }
    }
    [Fact]
    public async Task AnnotationTargetsCannotBecomeWrongWhenSurfaceIsEdited()
    {
        var word = await CreateWord();
        using var annotated = await Send("Moderator", "PUT", $"/api/admin/vocabulary/{word.Id}", Word(word.Version, word.Id));
        var current = (await annotated.Content.ReadFromJsonAsync<VocabularyView>())!;
        using var renamed = await Send("Moderator", "PUT", $"/api/admin/vocabulary/{word.Id}", Word(current.Version) with { Surface = "あなた" });
        await Error(renamed, 409, "curriculum.annotation_target");
    }
    [Fact]
    public async Task CorsPreflightAllowsActualPutFromApprovedOrigin()
    {
        using var client = Client(); using var request = new HttpRequestMessage(HttpMethod.Options, "/api/admin/vocabulary/00000000-0000-0000-0000-000000000011");
        request.Headers.Add("Access-Control-Request-Method", "PUT"); request.Headers.Add("Access-Control-Request-Headers", "authorization,content-type");
        using var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Contains("PUT", string.Join(",", response.Headers.GetValues("Access-Control-Allow-Methods")));
        Assert.Equal("https://localhost:5173", Assert.Single(response.Headers.GetValues("Access-Control-Allow-Origin")));
    }
    private async Task<VocabularyView> CreateWord()
    {
        using var response = await Send("Moderator", "POST", "/api/admin/vocabulary", Word());
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var word = (await response.Content.ReadFromJsonAsync<VocabularyView>())!;
        vocabularyCreated.Add(word.Id); return word;
    }

    [Fact]
    public async Task LearnerDoesNotReceiveDraftLookupTargetEvenIfStoredAnnotationIsInconsistent()
    {
        var course = await CourseStatus(await Course(), "publish");
        var lesson = await Lesson(course.Id); var visible = await CreateWord(); var hidden = await CreateWord();
        var content = await Link(lesson, visible.Id);
        _ = await LessonStatus(content.Lesson, "publish", "Moderator");
        await using (var scope = factory.Services.CreateAsyncScope())
            await Context(scope.ServiceProvider).ExampleAnnotations.Where(a => a.VocabularyExampleId == visible.Examples[0].Id && a.Text == "私")
                .ExecuteUpdateAsync(s => s.SetProperty(a => a.VocabularyId, hidden.Id));
        using var response = await Send("Learner", "GET", $"/api/lessons/{lesson.Id}/content");
        var result = (await response.Content.ReadFromJsonAsync<LessonContentView>())!;
        var segment = result.Vocabulary[0].Entry.Examples[0].Segments[0];
        Assert.Null(segment.VocabularyId); Assert.Equal("私", segment.Text); Assert.Equal("わたし", segment.Reading);
        using var direct = await Send("Learner", "GET", $"/api/vocabulary/{hidden.Id}");
        Assert.Equal(HttpStatusCode.NotFound, direct.StatusCode);
    }
    private async Task<LessonContentView> Link(LessonView lesson, params Guid[] vocabulary)
    {
        using var response = await Send("Moderator", "PUT", $"/api/admin/lessons/{lesson.Id}/vocabulary", new VocabularyLinksInput(lesson.Version,
            vocabulary.Select((id, i) => new VocabularyLinkInput(id, i, "Cách xưng hô")).ToArray()));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<LessonContentView>())!;
    }
}
