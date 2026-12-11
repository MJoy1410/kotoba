using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Kotoba.Api.Configuration;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Kotoba.IntegrationTests.Curriculum;

public sealed partial class CurriculumTests
{
    [Fact]
    public async Task MediaEditorialPreviewKeepsUploaderScopeAndCannotReusePublicGrantsOrBypassSession()
    {
        var privatePdf = await MediaAsset("Admin"); var ownAudio = await MediaAsset(kind: "Audio");
        using (var r = await Send("Learner", "POST", $"/api/admin/media/{privatePdf.Id}/access", new { })) Assert.Equal(HttpStatusCode.Forbidden, r.StatusCode);
        using (var r = await Send("Moderator", "POST", $"/api/admin/media/{privatePdf.Id}/access", new { })) Assert.Equal(HttpStatusCode.NotFound, r.StatusCode);
        using (var r = await Send("Moderator", "POST", $"/api/admin/media/{ownAudio.Id}/access", new { })) Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        using var grant = await Send("Admin", "POST", $"/api/admin/media/{privatePdf.Id}/access", new { }); Assert.Equal(HttpStatusCode.OK, grant.StatusCode);
        var cookie = grant.Headers.GetValues("Set-Cookie").Single().Split(';')[0];
        using var preview = Client(); preview.DefaultRequestHeaders.Add("Cookie", cookie);
        using (var r = await preview.GetAsync($"/api/admin/media/{privatePdf.Id}/content")) Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        using (var r = await preview.GetAsync($"/api/admin/media/{ownAudio.Id}/content")) Assert.Equal(HttpStatusCode.Unauthorized, r.StatusCode);
        using (var r = await preview.GetAsync("/api/admin/media")) Assert.Equal(HttpStatusCode.Unauthorized, r.StatusCode);
        using var wrongScope = Client(); wrongScope.DefaultRequestHeaders.Add("Cookie", cookie.Replace("kotoba.media.editorial.", "kotoba.media."));
        using (var r = await wrongScope.GetAsync($"/api/media/{privatePdf.Id}/content")) Assert.Equal(HttpStatusCode.Unauthorized, r.StatusCode);
        using (var r = await Send("Admin", "GET", "/api/admin/media?kind=Pdf&pageSize=1"))
        {
            var page = (await r.Content.ReadFromJsonAsync<Kotoba.Application.Curriculum.CurriculumPage<Kotoba.Application.Media.MediaView>>())!;
            Assert.Equal(1, page.Total); Assert.Single(page.Items); Assert.Equal("Pdf", page.Items[0].Kind);
        }
        using (var r = await Send("Admin", "GET", "/api/admin/media?kind=Unknown")) Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        var course = await CourseStatus(await Course(), "publish"); var lesson = await Lesson(course.Id);
        var attached = await SetMedia(lesson.Id, lesson.Version, privatePdf.Id, role: "Admin");
        await LessonStatus(lesson with { Version = attached.Version }, "publish", "Moderator");
        using var publicGrant = await Send("Learner", "POST", $"/api/media/{privatePdf.Id}/access", new { }); Assert.Equal(HttpStatusCode.OK, publicGrant.StatusCode);
        using var publicAsEditorial = Client(); publicAsEditorial.DefaultRequestHeaders.Add("Cookie", publicGrant.Headers.GetValues("Set-Cookie").Single().Split(';')[0].Replace("kotoba.media.", "kotoba.media.editorial."));
        using (var r = await publicAsEditorial.GetAsync($"/api/admin/media/{privatePdf.Id}/content")) Assert.Equal(HttpStatusCode.Unauthorized, r.StatusCode);
        await using var scope = factory.Services.CreateAsyncScope(); var db = Context(scope.ServiceProvider);
        var admin = await db.Users.SingleAsync(u => u.Email == Email("Admin"));
        await db.RefreshTokens.Where(t => t.UserId == admin.Id).ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, DateTime.UtcNow));
        using var revoked = await preview.GetAsync($"/api/admin/media/{privatePdf.Id}/content"); Assert.Equal(HttpStatusCode.Unauthorized, revoked.StatusCode);
    }
    [Fact]
    public async Task MediaAccessCookieIsFileScopedHttpOnlyExpiringAndCannotAuthorizeOtherApis()
    {
        var course = await CourseStatus(await Course(), "publish"); var lesson = await Lesson(course.Id);
        var pdf = await MediaAsset(); var audio = await MediaAsset(kind: "Audio");
        using (var denied = await Send("Learner", "POST", $"/api/media/{pdf.Id}/access", new { })) Assert.Equal(HttpStatusCode.NotFound, denied.StatusCode);
        var attached = await SetMedia(lesson.Id, lesson.Version, pdf.Id, audio.Id);
        lesson = await LessonStatus(lesson with { Version = attached.Version }, "publish", "Moderator");
        using var grant = await Send("Learner", "POST", $"/api/media/{pdf.Id}/access", new { });
        Assert.Equal(HttpStatusCode.OK, grant.StatusCode);
        var setCookie = grant.Headers.GetValues("Set-Cookie").Single(); var cookie = setCookie.Split(';')[0];
        Assert.Contains("httponly", setCookie, StringComparison.OrdinalIgnoreCase); Assert.Contains("secure", setCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=strict", setCookie, StringComparison.OrdinalIgnoreCase); Assert.Contains($"path=/api/media/{pdf.Id}/content", setCookie);
        Assert.True(grant.Headers.CacheControl?.NoStore); Assert.DoesNotContain("token", await grant.Content.ReadAsStringAsync(), StringComparison.OrdinalIgnoreCase);
        using var client = Client(); client.DefaultRequestHeaders.Add("Cookie", cookie);
        using (var r = await client.GetAsync($"/api/media/{pdf.Id}/content")) Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        using (var r = await client.SendAsync(new(HttpMethod.Head, $"/api/media/{pdf.Id}/content"))) { Assert.Equal(HttpStatusCode.OK, r.StatusCode); Assert.Empty(await r.Content.ReadAsByteArrayAsync()); }
        using (var r = await client.GetAsync($"/api/media/{audio.Id}/content")) Assert.Equal(HttpStatusCode.Unauthorized, r.StatusCode);
        using (var r = await client.GetAsync($"/api/admin/media/{pdf.Id}/content")) Assert.Equal(HttpStatusCode.Unauthorized, r.StatusCode);
        using (var r = await client.GetAsync($"/api/lessons/{lesson.Id}/media")) Assert.Equal(HttpStatusCode.Unauthorized, r.StatusCode);
        using (var r = await client.PostAsync($"/api/media/{pdf.Id}/access", null)) Assert.Equal(HttpStatusCode.Unauthorized, r.StatusCode);
        using var bad = Client(); bad.DefaultRequestHeaders.Add("Cookie", cookie + "tampered");
        using (var r = await bad.GetAsync($"/api/media/{pdf.Id}/content")) Assert.Equal(HttpStatusCode.Unauthorized, r.StatusCode);
        await CourseStatus(course, "unpublish");
        using (var r = await client.GetAsync($"/api/media/{pdf.Id}/content")) Assert.Equal(HttpStatusCode.NotFound, r.StatusCode);
    }
    [Fact]
    public async Task MediaAccessCookieCannotBypassExpiredGrantOriginOrRevokedSession()
    {
        var course = await CourseStatus(await Course(), "publish"); var lesson = await Lesson(course.Id); var audio = await MediaAsset(kind: "Audio");
        var attached = await SetMedia(lesson.Id, lesson.Version, audio: audio.Id);
        await LessonStatus(lesson with { Version = attached.Version }, "publish", "Moderator");
        using (var noOrigin = Client())
        {
            noOrigin.DefaultRequestHeaders.Authorization = new("Bearer", tokens["Learner"]); noOrigin.DefaultRequestHeaders.Remove("Origin");
            using var r = await noOrigin.PostAsync($"/api/media/{audio.Id}/access", null); Assert.Equal(HttpStatusCode.Forbidden, r.StatusCode);
        }
        using var grant = await Send("Learner", "POST", $"/api/media/{audio.Id}/access", new { });
        Assert.Equal(HttpStatusCode.OK, grant.StatusCode); var cookie = grant.Headers.GetValues("Set-Cookie").Single().Split(';')[0];
        await using var scope = factory.Services.CreateAsyncScope();
        var expired = scope.ServiceProvider.GetRequiredService<IDataProtectionProvider>().CreateProtector("Kotoba.MediaAccess.v1").ToTimeLimitedDataProtector()
            .Protect(JsonSerializer.Serialize(new MediaAccessPayload(audio.Id, Guid.NewGuid(), "stamp", Guid.NewGuid())), DateTimeOffset.UtcNow.AddMinutes(-1));
        using (var client = Client())
        {
            client.DefaultRequestHeaders.Add("Cookie", MediaAccessTickets.CookieName(audio.Id) + "=" + expired);
            using var r = await client.GetAsync($"/api/media/{audio.Id}/content"); Assert.Equal(HttpStatusCode.Unauthorized, r.StatusCode);
        }
        var db = Context(scope.ServiceProvider); var user = await db.Users.SingleAsync(u => u.Email == Email("Learner"));
        await db.RefreshTokens.Where(t => t.UserId == user.Id).ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, DateTime.UtcNow));
        using var revoked = Client(); revoked.DefaultRequestHeaders.Add("Cookie", cookie); revoked.DefaultRequestHeaders.Range = new(10, 20);
        using var response = await revoked.GetAsync($"/api/media/{audio.Id}/content"); Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
