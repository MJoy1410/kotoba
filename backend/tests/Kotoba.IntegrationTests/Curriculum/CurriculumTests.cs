using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Kotoba.Application.Authentication.Shared;
using Kotoba.Application.Authorization;
using Kotoba.Application.Curriculum;
using Kotoba.Infrastructure.Identity;
using Kotoba.Infrastructure.Persistence;
using Kotoba.IntegrationTests.Fixtures;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Kotoba.IntegrationTests.Curriculum;

[Collection("Identity database")]
public sealed partial class CurriculumTests(KotobaApiFactory factory) : IClassFixture<KotobaApiFactory>, IAsyncLifetime
{
    private readonly string suffix = Guid.NewGuid().ToString("N");
    private readonly string password = $"curriculum-passphrase-{Guid.NewGuid():N}";
    private readonly List<Guid> users = [];
    private readonly Dictionary<string, string> tokens = [];

    public async Task InitializeAsync()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = Context(scope.ServiceProvider);
        await db.Database.MigrateAsync();
        await scope.ServiceProvider.GetRequiredService<IdentitySeeder>().SeedAsync();
        var manager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        foreach (var role in new[] { "Admin", "Moderator", "Learner" })
        {
            var user = new ApplicationUser { UserName = Email(role), Email = Email(role), DisplayName = $"K10 {role}" };
            Assert.True((await manager.CreateAsync(user, password)).Succeeded);
            users.Add(user.Id);
            Assert.True((await manager.AddToRoleAsync(user, role)).Succeeded);
            using var client = Client();
            using var response = await client.PostAsJsonAsync("/api/auth/login", new { email = Email(role), password });
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            tokens[role] = (await response.Content.ReadFromJsonAsync<AuthResponse>())!.AccessToken;
        }
    }

    public async Task DisposeAsync()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = Context(scope.ServiceProvider);
        var courseIds = db.Courses.Where(c => users.Contains(c.CreatedBy)).Select(c => c.Id);
        var lessonIds = db.Lessons.Where(l => courseIds.Contains(l.CourseId)).Select(l => l.Id);
        var kanjiLessonIds = db.KanjiLessons.Where(l => courseIds.Contains(l.CourseId)).Select(l => l.Id);
        var media = await db.MediaAssets.Where(a => users.Contains(a.UploadedBy)).ToArrayAsync();
        await db.DocumentAttachments.Where(d => d.LessonId != null && lessonIds.Contains(d.LessonId.Value) || d.KanjiLessonId != null && kanjiLessonIds.Contains(d.KanjiLessonId.Value)).ExecuteDeleteAsync();
        await db.LessonAudioTracks.Where(a => lessonIds.Contains(a.LessonId)).ExecuteDeleteAsync();
        await db.MediaAssets.Where(a => users.Contains(a.UploadedBy)).ExecuteDeleteAsync();
        var mediaFiles = scope.ServiceProvider.GetRequiredService<Kotoba.Application.Media.IMediaFiles>();
        foreach (var asset in media) mediaFiles.Remove(asset.StorageKey);
        await db.UserLessonNotes.Where(p => lessonIds.Contains(p.LessonId)).ExecuteDeleteAsync();
        await db.UserLessonProgress.Where(p => lessonIds.Contains(p.LessonId)).ExecuteDeleteAsync();
        await db.UserKanjiLessonNotes.Where(p => kanjiLessonIds.Contains(p.KanjiLessonId)).ExecuteDeleteAsync();
        await db.UserKanjiLessonProgress.Where(p => kanjiLessonIds.Contains(p.KanjiLessonId)).ExecuteDeleteAsync();
        await db.KanjiLessonItems.Where(i => kanjiLessonIds.Contains(i.KanjiLessonId)).ExecuteDeleteAsync();
        await db.KanjiLessons.Where(l => courseIds.Contains(l.CourseId)).ExecuteDeleteAsync();
        await db.VocabularyKanji.Where(l => vocabularyCreated.Contains(l.VocabularyId)).ExecuteDeleteAsync();
        await db.KanjiCharacters.Where(k => kanjiCreated.Contains(k.Id)).ExecuteDeleteAsync();
        var grammarIds = db.GrammarPoints.Where(g => lessonIds.Contains(g.LessonId)).Select(g => g.Id);
        var grammarExamples = db.GrammarExamples.Where(e => grammarIds.Contains(e.GrammarPointId)).Select(e => e.Id);
        var vocabExamples = db.VocabularyExamples.Where(e => vocabularyCreated.Contains(e.VocabularyId)).Select(e => e.Id);
        await db.ExampleAnnotations.Where(a => a.GrammarExampleId.HasValue && grammarExamples.Contains(a.GrammarExampleId.Value) || a.VocabularyExampleId.HasValue && vocabExamples.Contains(a.VocabularyExampleId.Value)).ExecuteDeleteAsync();
        await db.GrammarExamples.Where(e => grammarIds.Contains(e.GrammarPointId)).ExecuteDeleteAsync();
        await db.GrammarPoints.Where(g => lessonIds.Contains(g.LessonId)).ExecuteDeleteAsync();
        await db.LessonVocabulary.Where(l => lessonIds.Contains(l.LessonId)).ExecuteDeleteAsync();
        await db.VocabularyExamples.Where(e => vocabularyCreated.Contains(e.VocabularyId)).ExecuteDeleteAsync();
        await db.VocabularyEntries.Where(v => vocabularyCreated.Contains(v.Id)).ExecuteDeleteAsync();
        await db.Lessons.Where(l => courseIds.Contains(l.CourseId)).ExecuteDeleteAsync();
        await db.Courses.Where(c => users.Contains(c.CreatedBy)).ExecuteDeleteAsync();
        await db.RefreshTokens.Where(t => users.Contains(t.UserId)).ExecuteDeleteAsync();
        await db.Users.Where(u => users.Contains(u.Id)).ExecuteDeleteAsync();
    }

    [Theory]
    [InlineData(null, "/api/courses", 401)]
    [InlineData(null, "/api/admin/courses", 401)]
    [InlineData("Learner", "/api/admin/courses", 403)]
    [InlineData("Moderator", "/api/admin/courses", 200)]
    [InlineData("Admin", "/api/admin/courses", 200)]
    public async Task ReadAuthorizationAndNoStore(string? role, string path, int expected)
    {
        using var response = await Send(role, "GET", path);
        Assert.Equal(expected, (int)response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
    }

    [Fact]
    public async Task ModeratorPublishesDirectlyAndLearnerCanOpenLaterLessonWithoutProgress()
    {
        var course = await Course();
        var first = await Lesson(course.Id, 1);
        var later = await Lesson(course.Id, 25);
        using var hidden = await Send("Learner", "GET", $"/api/lessons/{later.Id}");
        Assert.Equal(HttpStatusCode.NotFound, hidden.StatusCode);
        using var blocked = await Send("Moderator", "POST", $"/api/admin/lessons/{later.Id}/publish", new { later.Version });
        await Error(blocked, 409, "curriculum.course_unavailable");
        course = await CourseStatus(course, "publish");
        later = await LessonStatus(later, "publish", "Moderator");
        Assert.Equal("Published", later.Status);
        Assert.NotNull(later.PublishedAt);
        using var available = await Send("Learner", "GET", $"/api/lessons/{later.Id}?userId={Guid.NewGuid()}");
        Assert.Equal(HttpStatusCode.OK, available.StatusCode);
        Assert.Equal(later.Id, (await available.Content.ReadFromJsonAsync<LessonView>())!.Id);
        using var list = await Send("Learner", "GET", $"/api/courses/{course.Id}/lessons");
        var page = (await list.Content.ReadFromJsonAsync<CurriculumPage<LessonView>>())!;
        Assert.Equal(later.Id, Assert.Single(page.Items).Id);
        Assert.DoesNotContain(first.Id, page.Items.Select(l => l.Id));
        using var courseList = await Send("Learner", "GET", $"/api/courses?query={suffix}");
        var json = await courseList.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(course.Id.ToString(), json.GetProperty("items")[0].GetProperty("id").GetString());
        Assert.False(json.GetProperty("items")[0].TryGetProperty("createdBy", out _));
        Assert.False((await available.Content.ReadAsStringAsync()).Contains("securityStamp", StringComparison.OrdinalIgnoreCase));
    }

    [Theory]
    [InlineData("Moderator")]
    [InlineData("Learner")]
    public async Task CourseMutationsRequireAdmin(string role)
    {
        var course = await Course();
        using var create = await Send(role, "POST", "/api/admin/courses", CourseBody());
        Assert.Equal(HttpStatusCode.Forbidden, create.StatusCode);
        using var edit = await Send(role, "PUT", $"/api/admin/courses/{course.Id}", CourseBody(course.Version));
        Assert.Equal(HttpStatusCode.Forbidden, edit.StatusCode);
        foreach (var action in new[] { "publish", "unpublish", "archive" })
        {
            using var response = await Send(role, "POST", $"/api/admin/courses/{course.Id}/{action}", new { course.Version });
            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        }
    }

    [Fact]
    public async Task DraftEditAndPublishedEditHaveDifferentPermissions()
    {
        var course = await CourseStatus(await Course(), "publish");
        var lesson = await Lesson(course.Id);
        using var edit = await Send("Moderator", "PUT", $"/api/admin/lessons/{lesson.Id}", LessonBody(lesson.Version, title: "  Bài mới 日本語  "));
        Assert.Equal(HttpStatusCode.OK, edit.StatusCode);
        lesson = (await edit.Content.ReadFromJsonAsync<LessonView>())!;
        Assert.Equal("Bài mới 日本語", lesson.Title);
        lesson = await LessonStatus(lesson, "publish", "Moderator");
        using var forbidden = await Send("Moderator", "PUT", $"/api/admin/lessons/{lesson.Id}", LessonBody(lesson.Version));
        await Error(forbidden, 403, "curriculum.forbidden");
        foreach (var action in new[] { "unpublish", "archive" })
        {
            using var response = await Send("Moderator", "POST", $"/api/admin/lessons/{lesson.Id}/{action}", new { lesson.Version });
            await Error(response, 403, "curriculum.forbidden");
        }
        using var adminEdit = await Send("Admin", "PUT", $"/api/admin/lessons/{lesson.Id}", LessonBody(lesson.Version));
        Assert.Equal(HttpStatusCode.OK, adminEdit.StatusCode);
        using var learnerCreate = await Send("Learner", "POST", $"/api/admin/courses/{course.Id}/lessons", LessonBody());
        Assert.Equal(HttpStatusCode.Forbidden, learnerCreate.StatusCode);
    }

    [Theory]
    [InlineData("unpublish")]
    [InlineData("archive")]
    public async Task ParentVisibilityControlsAllChildren(string action)
    {
        var course = await CourseStatus(await Course(), "publish");
        var lesson = await LessonStatus(await Lesson(course.Id), "publish", "Moderator");
        course = await CourseStatus(course, action);
        foreach (var path in new[] { $"/api/lessons/{lesson.Id}", $"/api/courses/{course.Id}/lessons" })
        {
            using var hidden = await Send("Learner", "GET", path);
            await Error(hidden, 404, "curriculum.not_found");
        }
        using var list = await Send("Learner", "GET", $"/api/courses?query={suffix}");
        Assert.Empty((await list.Content.ReadFromJsonAsync<CurriculumPage<CourseView>>())!.Items);
        if (action == "unpublish")
        {
            course = await CourseStatus(course, "publish");
            using var restored = await Send("Learner", "GET", $"/api/lessons/{lesson.Id}");
            Assert.Equal(HttpStatusCode.OK, restored.StatusCode);
        }
        else
        {
            using var create = await Send("Moderator", "POST", $"/api/admin/courses/{course.Id}/lessons", LessonBody());
            await Error(create, 409, "curriculum.course_unavailable");
            using var edit = await Send("Admin", "PUT", $"/api/admin/courses/{course.Id}", CourseBody(course.Version));
            await Error(edit, 409, "curriculum.archived");
        }
    }

    [Fact]
    public async Task LessonArchiveAndUnpublishHideDirectReadsAndLists()
    {
        var course = await CourseStatus(await Course(), "publish");
        var lesson = await LessonStatus(await Lesson(course.Id), "publish", "Moderator");
        lesson = await LessonStatus(lesson, "unpublish", "Admin");
        using (var hidden = await Send("Learner", "GET", $"/api/lessons/{lesson.Id}")) Assert.Equal(HttpStatusCode.NotFound, hidden.StatusCode);
        lesson = await LessonStatus(lesson, "publish", "Moderator");
        lesson = await LessonStatus(lesson, "archive", "Admin");
        using var archived = await Send("Learner", "GET", $"/api/lessons/{lesson.Id}");
        Assert.Equal(HttpStatusCode.NotFound, archived.StatusCode);
        using var edit = await Send("Admin", "PUT", $"/api/admin/lessons/{lesson.Id}", LessonBody(lesson.Version));
        await Error(edit, 409, "curriculum.archived");
    }

    [Fact]
    public async Task PaginationSearchAndSlugUniquenessAreScoped()
    {
        var course = await Course();
        for (var i = 0; i < 3; i++) _ = await Lesson(course.Id, i);
        using var first = await Send("Moderator", "GET", $"/api/admin/courses/{course.Id}/lessons?pageSize=2&query=BÀI");
        var page = (await first.Content.ReadFromJsonAsync<CurriculumPage<LessonView>>())!;
        Assert.Equal(3, page.Total); Assert.Equal(2, page.Items.Length);
        using var second = await Send("Moderator", "GET", $"/api/admin/courses/{course.Id}/lessons?pageSize=2&page=2");
        Assert.Single((await second.Content.ReadFromJsonAsync<CurriculumPage<LessonView>>())!.Items);
        using var duplicate = await Send("Admin", "POST", "/api/admin/courses", CourseBody());
        await Error(duplicate, 409, "curriculum.slug_in_use");
        using var lessonDuplicate = await Send("Moderator", "POST", $"/api/admin/courses/{course.Id}/lessons", LessonBody(order: 0));
        await Error(lessonDuplicate, 409, "curriculum.slug_in_use");
        var other = await Course("other");
        _ = await Lesson(other.Id, 0);
        using var detail = await Send("Moderator", "GET", $"/api/admin/courses/{other.Id}");
        Assert.Equal(HttpStatusCode.OK, detail.StatusCode);
    }

    [Theory]
    [InlineData("?page=0")]
    [InlineData("?pageSize=101")]
    [InlineData("?page=100001")]
    [InlineData("?pageSize=oops")]
    public async Task BoundsAndBindingAreChecked(string query)
    {
        using var response = await Send("Learner", "GET", "/api/courses" + query);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task NormalizeBeforeValidateAndDoNotAcceptClientStatusOrCreator()
    {
        using var invalid = await Send("Admin", "POST", "/api/admin/courses", new { slug = "bad--slug", title = " ", jlptLevel = "N3", sortOrder = -1 });
        await Error(invalid, 400, "validation_failed");
        using var response = await Send("Admin", "POST", "/api/admin/courses", new { slug = $"  NORMAL-{suffix}  ", title = "  日本語 N5  ", jlptLevel = " n5 ", sortOrder = 0, status = "Published", createdBy = users[2] });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var row = (await response.Content.ReadFromJsonAsync<CourseView>())!;
        Assert.Equal($"normal-{suffix}", row.Slug); Assert.Equal("日本語 N5", row.Title); Assert.Equal("Draft", row.Status);
        await using var scope = factory.Services.CreateAsyncScope();
        Assert.Equal(users[0], (await Context(scope.ServiceProvider).Courses.FindAsync(row.Id))!.CreatedBy);
        using var nullBody = await Send("Admin", "POST", "/api/admin/courses", JsonDocument.Parse("null").RootElement);
        Assert.Equal(HttpStatusCode.BadRequest, nullBody.StatusCode);
    }

    [Fact]
    public async Task ConcurrentEditsAndPublishRejectStaleVersions()
    {
        var course = await Course();
        var first = Send("Admin", "PUT", $"/api/admin/courses/{course.Id}", CourseBody(course.Version, title: "First"));
        var second = Send("Admin", "PUT", $"/api/admin/courses/{course.Id}", CourseBody(course.Version, title: "Second"));
        var results = await Task.WhenAll(first, second);
        try { Assert.Equal(new[] { 200, 409 }, results.Select(r => (int)r.StatusCode).Order().ToArray()); }
        finally { foreach (var r in results) r.Dispose(); }
        using var stale = await Send("Admin", "POST", $"/api/admin/courses/{course.Id}/publish", new { course.Version });
        await Error(stale, 409, "curriculum.changed");
        using var missing = await Send("Admin", "POST", $"/api/admin/courses/{course.Id}/publish", new { });
        await Error(missing, 400, "validation_failed");
    }

    [Fact]
    public async Task ParentArchiveRacingLessonPublishNeverLeaksContent()
    {
        var course = await CourseStatus(await Course(), "publish");
        var lesson = await Lesson(course.Id);
        var results = await Task.WhenAll(Send("Admin", "POST", $"/api/admin/courses/{course.Id}/archive", new { course.Version }),
            Send("Moderator", "POST", $"/api/admin/lessons/{lesson.Id}/publish", new { lesson.Version }));
        try { Assert.Equal(HttpStatusCode.OK, results[0].StatusCode); Assert.Contains((int)results[1].StatusCode, new[] { 200, 409 }); }
        finally { foreach (var r in results) r.Dispose(); }
        using var hidden = await Send("Learner", "GET", $"/api/lessons/{lesson.Id}");
        Assert.Equal(HttpStatusCode.NotFound, hidden.StatusCode);
    }

    [Fact]
    public async Task WritesRequireExactOriginAndValidSession()
    {
        using var client = Client(); client.DefaultRequestHeaders.Remove("Origin");
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/admin/courses") { Content = JsonContent.Create(CourseBody()) };
        request.Headers.Authorization = new("Bearer", tokens["Admin"]);
        using var missingOrigin = await client.SendAsync(request);
        await Error(missingOrigin, 403, "origin_not_allowed");
        await using (var scope = factory.Services.CreateAsyncScope())
            await Context(scope.ServiceProvider).Users.Where(u => u.Id == users[1]).ExecuteUpdateAsync(s => s.SetProperty(u => u.IsActive, false));
        using var revoked = await Send("Moderator", "GET", "/api/admin/courses");
        Assert.Equal(HttpStatusCode.Unauthorized, revoked.StatusCode);
    }

    private string Email(string role) => $"K10-{role}-{suffix}@example.test";
    private object CourseBody(Guid? version = null, string? title = null, string extra = "", string kind = "Japanese") => new { slug = $"course-{extra}{suffix}", title = title ?? $"Khóa {suffix}", description = "説明", jlptLevel = "N5", sortOrder = 0, version, kind };
    private static object LessonBody(Guid? version = null, int order = 1, string title = "Bài học 日本語") => new { slug = $"bai-{order}", title, summary = "Tóm tắt", sortOrder = order, version };
    private async Task<CourseView> Course(string extra = "", string kind = "Japanese")
    {
        using var r = await Send("Admin", "POST", "/api/admin/courses", CourseBody(extra: extra, kind: kind));
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        return (await r.Content.ReadFromJsonAsync<CourseView>())!;
    }
    private async Task<LessonView> Lesson(Guid courseId, int order = 1)
    {
        using var r = await Send("Moderator", "POST", $"/api/admin/courses/{courseId}/lessons", LessonBody(order: order));
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        return (await r.Content.ReadFromJsonAsync<LessonView>())!;
    }
    private async Task<CourseView> CourseStatus(CourseView row, string action)
    {
        using var r = await Send("Admin", "POST", $"/api/admin/courses/{row.Id}/{action}", new { row.Version });
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        return (await r.Content.ReadFromJsonAsync<CourseView>())!;
    }
    private async Task<LessonView> LessonStatus(LessonView row, string action, string role)
    {
        using var r = await Send(role, "POST", $"/api/admin/lessons/{row.Id}/{action}", new { row.Version });
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        return (await r.Content.ReadFromJsonAsync<LessonView>())!;
    }
    private HttpClient Client()
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new("https://localhost:7041"), HandleCookies = false });
        client.DefaultRequestHeaders.Add("Origin", "https://localhost:5173");
        return client;
    }
    private async Task<HttpResponseMessage> Send(string? role, string method, string path, object? body = null)
    {
        using var client = Client();
        using var request = new HttpRequestMessage(new HttpMethod(method), path);
        if (role is not null) request.Headers.Authorization = new("Bearer", tokens[role]);
        if (body is not null) request.Content = JsonContent.Create(body);
        return await client.SendAsync(request);
    }
    private static async Task Error(HttpResponseMessage r, int status, string code)
    {
        Assert.Equal(status, (int)r.StatusCode);
        Assert.Equal(code, (await r.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());
    }
    private static KotobaDbContext Context(IServiceProvider services)
    {
        var db = services.GetRequiredService<KotobaDbContext>();
        Assert.Equal(KotobaApiFactory.TestDatabaseName, db.Database.GetDbConnection().Database);
        return db;
    }
}
