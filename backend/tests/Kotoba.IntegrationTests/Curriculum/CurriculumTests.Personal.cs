using System.Net;
using System.Net.Http.Json;
using Kotoba.Application.Learning;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Kotoba.IntegrationTests.Curriculum;

public sealed partial class CurriculumTests
{
    [Fact]
    public async Task PersonalKanjiNotesPersistWithOwnerVersionAndPublicationGates()
    {
        var c = await CourseStatus(await Course(kind: "Kanji"), "publish");
        var l = (await SetKanjiItems(await CreateKanjiLesson(c.Id), (await CreateKanji("一")).Id)).Lesson;
        l = await KanjiStatus(l, "publish");
        var path = $"/api/kanji-lessons/{l.Id}/note";
        NoteView note;
        using (var r = await Send("Learner", "PUT", path, new NoteInput(null, "Nhớ chữ 一"))) {
            Assert.Equal(HttpStatusCode.OK, r.StatusCode); note = (await r.Content.ReadFromJsonAsync<NoteView>())!;
        }
        Assert.Equal(note, (await Personal(l.Id, kanji: true)).Note);
        Assert.Null((await Personal(l.Id, "Admin", true)).Note);
        using (var r = await Send("Admin", "PUT", path, new NoteInput(note.Version, "Không được sửa của learner"))) await Error(r, 409, "curriculum.changed");
        using (var r = await Send("Learner", "PUT", path, new NoteInput(note.Version, "Bản mới"))) Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        using (var r = await Send("Learner", "PUT", path, new NoteInput(note.Version, "Tab cũ"))) await Error(r, 409, "curriculum.changed");
        using (var r = await Send("Learner", "PUT", $"/api/lessons/{l.Id}/note", new NoteInput(null, "Sai loại bài"))) Assert.Equal(HttpStatusCode.NotFound, r.StatusCode);
        using (var r = await Send("Learner", "PUT", path, new NoteInput(null, new string('a', 10001)))) Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        c = await CourseStatus(c, "unpublish");
        using (var r = await Send("Learner", "GET", $"/api/kanji-lessons/{l.Id}/personal")) Assert.Equal(HttpStatusCode.NotFound, r.StatusCode);
        _ = await CourseStatus(c, "publish");
        Assert.Equal("Bản mới", (await Personal(l.Id, kanji: true)).Note!.Body);
    }
    private async Task<PersonalLearningView> Personal(Guid id, string role = "Learner", bool kanji = false)
    {
        using var r = await Send(role, "GET", $"/api/{(kanji ? "kanji-lessons" : "lessons")}/{id}/personal");
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        Assert.True(r.Headers.CacheControl?.NoStore);
        return (await r.Content.ReadFromJsonAsync<PersonalLearningView>())!;
    }
    private async Task<ProgressView> Study(Guid id, Guid? version, string action = "study", string? section = "words", bool kanji = false)
    {
        using var r = await Send("Learner", "PUT", $"/api/{(kanji ? "kanji-lessons" : "lessons")}/{id}/progress", new ProgressInput(version, action, section));
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        return (await r.Content.ReadFromJsonAsync<ProgressView>())!;
    }
    [Fact]
    public async Task PersonalProgressPersistsCompletionResumeAndSeparatesAccountsAndVisibility()
    {
        var c = await CourseStatus(await Course(), "publish");
        var l = await LessonStatus(await Lesson(c.Id), "publish", "Moderator");
        Assert.Null((await Personal(l.Id)).Progress);
        var p = await Study(l.Id, null);
        var started = p.StartedAt;
        p = await Study(l.Id, p.Version, "complete", "grammar");
        var completed = p.CompletedAt; Assert.NotNull(completed);
        p = await Study(l.Id, p.Version, "study", "media");
        Assert.Equal(completed, p.CompletedAt); Assert.Equal(started, p.StartedAt);
        Assert.Equal(p, (await Personal(l.Id)).Progress);
        Assert.Null((await Personal(l.Id, "Admin")).Progress);
        using (var r = await Send("Admin", "PUT", $"/api/lessons/{l.Id}/progress", new ProgressInput(p.Version, "reopen"))) await Error(r, 409, "curriculum.changed");
        p = await Study(l.Id, p.Version, "reopen"); Assert.Null(p.CompletedAt);
        c = await CourseStatus(c, "unpublish");
        using (var r = await Send("Learner", "GET", $"/api/lessons/{l.Id}/personal")) Assert.Equal(HttpStatusCode.NotFound, r.StatusCode);
        using (var r = await Send("Learner", "PUT", $"/api/lessons/{l.Id}/progress", new ProgressInput(p.Version, "complete"))) Assert.Equal(HttpStatusCode.NotFound, r.StatusCode);
        _ = await CourseStatus(c, "publish");
        Assert.Equal(p, (await Personal(l.Id)).Progress);
    }
    [Fact]
    public async Task PersonalNotesFirstCreateAndTwoTabUpdatesNeverOverwriteAndIgnoreSpoofedOwner()
    {
        var c = await CourseStatus(await Course(), "publish");
        var l = await LessonStatus(await Lesson(c.Id), "publish", "Moderator");
        var path = $"/api/lessons/{l.Id}/note";
        var races = await Task.WhenAll(Send("Learner", "PUT", path, new NoteInput(null, "私のノート")), Send("Learner", "PUT", path, new NoteInput(null, "競合")));
        try { Assert.Single(races, r => r.StatusCode == HttpStatusCode.OK); Assert.Single(races, r => r.StatusCode == HttpStatusCode.Conflict); }
        finally { foreach (var r in races) r.Dispose(); }
        var first = (await Personal(l.Id)).Note!;
        Assert.Null((await Personal(l.Id)).Progress);
        using (var r = await Send("Learner", "PUT", path, new NoteInput(first.Version, "<script>plain text</script>\n日本語"))) Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        using (var r = await Send("Learner", "PUT", path, new NoteInput(first.Version, "stale tab"))) await Error(r, 409, "curriculum.changed");
        var current = (await Personal(l.Id)).Note!;
        Assert.Equal("<script>plain text</script>\n日本語", current.Body);
        Assert.Null((await Personal(l.Id, "Admin")).Note);
        using (var r = await Send("Admin", "PUT", path, new { version = (Guid?)null, body = "admin personal", userId = users[2] })) Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        Assert.Equal(current, (await Personal(l.Id)).Note);
        using (var r = await Send("Learner", "PUT", path, new NoteInput(current.Version, ""))) Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        Assert.Equal("", (await Personal(l.Id)).Note!.Body);
    }
    [Fact]
    public async Task PersonalKanjiProgressUsesIndependentTargetAndRetainsCompletionOnResume()
    {
        var c = await CourseStatus(await Course(kind: "Kanji"), "publish");
        var l = await CreateKanjiLesson(c.Id);
        l = (await SetKanjiItems(l, (await CreateKanji("一")).Id)).Lesson;
        l = await KanjiStatus(l, "publish");
        var p = await Study(l.Id, null, section: null, kanji: true);
        p = await Study(l.Id, p.Version, "complete", null, true);
        var completed = p.CompletedAt;
        p = await Study(l.Id, p.Version, section: null, kanji: true);
        Assert.Equal(completed, p.CompletedAt); Assert.Null(p.LastSection);
        Assert.Equal(p, (await Personal(l.Id, kanji: true)).Progress);
        Assert.Null((await Personal(l.Id, "Admin", true)).Progress);
        using (var r = await Send("Learner", "PUT", $"/api/kanji-lessons/{l.Id}/progress", new ProgressInput(p.Version, "study", "words"))) Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        using (var r = await Send("Learner", "GET", $"/api/lessons/{l.Id}/personal")) Assert.Equal(HttpStatusCode.NotFound, r.StatusCode);
    }
    [Fact]
    public async Task PersonalWritesValidateInputAndRequireLiveSessionExactOriginAndPublishedLesson()
    {
        var c = await CourseStatus(await Course(), "publish"); var l = await Lesson(c.Id);
        using (var r = await Send("Learner", "PUT", $"/api/lessons/{l.Id}/note", new NoteInput(null, "draft"))) Assert.Equal(HttpStatusCode.NotFound, r.StatusCode);
        l = await LessonStatus(l, "publish", "Moderator");
        using (var r = await Send(null, "GET", $"/api/lessons/{l.Id}/personal")) Assert.Equal(HttpStatusCode.Unauthorized, r.StatusCode);
        foreach (var body in new string?[] { null, new('a', 10001), "\0" })
        { using var r = await Send("Learner", "PUT", $"/api/lessons/{l.Id}/note", new NoteInput(null, body)); Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode); }
        using (var r = await Send("Learner", "PUT", $"/api/lessons/{l.Id}/progress", new ProgressInput(null, "unlock"))) Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        using (var r = await Send("Learner", "PUT", $"/api/lessons/{l.Id}/progress", new ProgressInput(Guid.Empty, "study"))) Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        using var client = Client(); client.DefaultRequestHeaders.Remove("Origin"); client.DefaultRequestHeaders.Authorization = new("Bearer", tokens["Learner"]);
        using (var r = await client.PutAsJsonAsync($"/api/lessons/{l.Id}/note", new NoteInput(null, "no origin"))) await Error(r, 403, "origin_not_allowed");
        await using (var scope = factory.Services.CreateAsyncScope())
            await Context(scope.ServiceProvider).Users.Where(u => u.Id == users[2]).ExecuteUpdateAsync(s => s.SetProperty(u => u.IsActive, false));
        using (var r = await Send("Learner", "PUT", $"/api/lessons/{l.Id}/note", new NoteInput(null, "revoked"))) Assert.Equal(HttpStatusCode.Unauthorized, r.StatusCode);
    }
}
