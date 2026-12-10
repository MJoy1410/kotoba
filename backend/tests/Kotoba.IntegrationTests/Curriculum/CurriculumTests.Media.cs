using System.Net;
using System.Net.Http.Json;
using System.Text;
using Kotoba.Application.Curriculum;
using Kotoba.Application.Media;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;

namespace Kotoba.IntegrationTests.Curriculum;

public sealed partial class CurriculumTests
{
    private static byte[] PdfBytes => Encoding.ASCII.GetBytes("%PDF-1.4\n1 0 obj <</Type /Catalog>> endobj\ntrailer <</Root 1 0 R>>\n%%EOF\n");
    private static byte[] WavBytes()
    {
        using var stream = new MemoryStream(); using var writer = new BinaryWriter(stream);
        writer.Write("RIFF"u8); writer.Write(196); writer.Write("WAVEfmt "u8); writer.Write(16); writer.Write((short)1); writer.Write((short)1);
        writer.Write(8000); writer.Write(16000); writer.Write((short)2); writer.Write((short)16); writer.Write("data"u8); writer.Write(160); writer.Write(new byte[160]);
        return stream.ToArray();
    }
    private async Task<HttpResponseMessage> UploadMedia(string? role, string kind, string name, byte[] bytes, bool origin = true)
    {
        using var client = Client(); if (!origin) client.DefaultRequestHeaders.Remove("Origin");
        if (role is not null) client.DefaultRequestHeaders.Authorization = new("Bearer", tokens[role]);
        using var form = new MultipartFormDataContent(); form.Add(new StringContent(kind), "kind");
        // MIME is deliberately untrusted: server must derive its response from bytes/type.
        form.Add(new ByteArrayContent(bytes), "file", name);
        return await client.PostAsync("/api/admin/media", form);
    }
    private async Task<MediaView> MediaAsset(string role = "Moderator", string kind = "Pdf")
    {
        using var r = await UploadMedia(role, kind, kind == "Pdf" ? "lesson.pdf" : kind == "Audio" ? "track.wav" : "import.csv", kind == "Pdf" ? PdfBytes : kind == "Audio" ? WavBytes() : Encoding.UTF8.GetBytes("surface,reading\n私,わたし\n"));
        Assert.Equal(HttpStatusCode.Created, r.StatusCode); Assert.DoesNotContain("storageKey", await r.Content.ReadAsStringAsync()); return (await r.Content.ReadFromJsonAsync<MediaView>())!;
    }
    private async Task<LessonMediaView> SetMedia(Guid lessonId, Guid version, Guid? pdf = null, Guid? audio = null, string role = "Moderator", bool kanji = false)
    {
        var input = new MediaInput(version, pdf.HasValue ? [new(pdf.Value, "Tài liệu", 1, 2, 0)] : [], audio.HasValue ? [new(audio.Value, "Track 1", null, null, 0)] : []);
        using var r = await Send(role, "PUT", $"/api/admin/{(kanji ? "kanji-lessons" : "lessons")}/{lessonId}/media", input);
        Assert.Equal(HttpStatusCode.OK, r.StatusCode); return (await r.Content.ReadFromJsonAsync<LessonMediaView>())!;
    }

    [Theory]
    [InlineData(null, "/api/admin/media", 401)]
    [InlineData("Learner", "/api/admin/media", 403)]
    [InlineData("Moderator", "/api/admin/media", 200)]
    [InlineData(null, "/api/media/00000000-0000-0000-0000-000000000001/content", 401)]
    public async Task MediaReadBoundaries(string? role, string path, int status)
    {
        using var r = await Send(role, "GET", path); Assert.Equal(status, (int)r.StatusCode); Assert.True(r.Headers.CacheControl?.NoStore);
    }
    [Fact]
    public async Task MediaUploadNeedsPermissionOriginAndValidContentWithoutResidualMetadata()
    {
        using (var r = await UploadMedia(null, "Pdf", "x.pdf", PdfBytes)) Assert.Equal(HttpStatusCode.Unauthorized, r.StatusCode);
        using (var r = await UploadMedia("Learner", "Pdf", "x.pdf", PdfBytes)) Assert.Equal(HttpStatusCode.Forbidden, r.StatusCode);
        using (var r = await UploadMedia("Moderator", "Pdf", "x.pdf", PdfBytes, false)) Assert.Equal(HttpStatusCode.Forbidden, r.StatusCode);
        foreach (var (kind, name, bytes) in new[] { ("Pdf", "fake.pdf", "<html>bad</html>"u8.ToArray()), ("Audio", "fake.mp3", "ID3-garbage-not-a-frame"u8.ToArray()), ("Pdf", "wrong.exe", PdfBytes), ("ImportFile", "bad.csv", new byte[] { 0xff, 0xfe, 0, 0 }), ("Pdf", "empty.pdf", Array.Empty<byte>()) })
        {
            using var r = await UploadMedia("Moderator", kind, name, bytes); Assert.Equal(HttpStatusCode.UnsupportedMediaType, r.StatusCode);
        }
        using (var r = await UploadMedia("Moderator", "Pdf", "../path.pdf", PdfBytes)) Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        using (var r = await UploadMedia("Moderator", "ImportFile", "large.csv", new byte[2 * 1024 * 1024 + 1])) Assert.Equal(HttpStatusCode.RequestEntityTooLarge, r.StatusCode);
        await using var scope = factory.Services.CreateAsyncScope(); Assert.False(await Context(scope.ServiceProvider).MediaAssets.AnyAsync(a => users.Contains(a.UploadedBy)));
        var root = scope.ServiceProvider.GetRequiredService<IConfiguration>()["Storage:RootPath"]!;
        if (Directory.Exists(root)) Assert.Empty(Directory.EnumerateFiles(root));
    }
    [Fact]
    public async Task MediaAcceptsMp3AndAudioOnlyM4aContainersButRejectsVideoAndTruncatedFrames()
    {
        var mp3 = new byte[417]; mp3[0] = 255; mp3[1] = 251; mp3[2] = 144;
        using (var r = await UploadMedia("Moderator", "Audio", "track.mp3", mp3)) Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        using (var r = await UploadMedia("Moderator", "Audio", "short.mp3", mp3[..40])) Assert.Equal(HttpStatusCode.UnsupportedMediaType, r.StatusCode);
        static byte[] Box(string type, byte[] bytes) { var result = new byte[bytes.Length + 8]; System.Buffers.Binary.BinaryPrimitives.WriteInt32BigEndian(result, result.Length); Encoding.ASCII.GetBytes(type).CopyTo(result, 4); bytes.CopyTo(result, 8); return result; }
        foreach (var handler in new[] { "soun", "vide" })
        {
            var container = Box("ftyp", "M4A \0\0\0\0"u8.ToArray()).Concat(Box("moov", Box("trak", Box("mdia", Box("hdlr", new byte[8].Concat(Encoding.ASCII.GetBytes(handler)).ToArray()))))).Concat(Box("mdat", new byte[128])).ToArray();
            using var r = await UploadMedia("Moderator", "Audio", "track.m4a", container);
            Assert.Equal(handler == "soun" ? HttpStatusCode.Created : HttpStatusCode.UnsupportedMediaType, r.StatusCode);
        }
    }
    [Fact]
    public async Task MediaPublicationRangeAndRevocationFollowBothParents()
    {
        var course = await Course(); var lesson = await Lesson(course.Id);
        var pdf = await MediaAsset(); var audio = await MediaAsset(kind: "Audio");
        Assert.Equal("audio/wav", audio.ContentType);
        var media = await SetMedia(lesson.Id, lesson.Version, pdf.Id, audio.Id);
        lesson = lesson with { Version = media.Version };
        using (var r = await Send("Learner", "GET", $"/api/media/{audio.Id}/content")) Assert.Equal(HttpStatusCode.NotFound, r.StatusCode);
        course = await CourseStatus(course, "publish"); lesson = await LessonStatus(lesson, "publish", "Moderator");
        using (var r = await Send("Learner", "GET", $"/api/lessons/{lesson.Id}/media"))
        {
            Assert.Equal(HttpStatusCode.OK, r.StatusCode); var view = (await r.Content.ReadFromJsonAsync<LessonMediaView>())!;
            Assert.Single(view.Documents); Assert.Single(view.Audio); Assert.Null(view.Audio[0].TranscriptJa);
        }
        using var client = Client(); client.DefaultRequestHeaders.Authorization = new("Bearer", tokens["Learner"]);
        client.DefaultRequestHeaders.Range = new(10, 29);
        using (var r = await client.GetAsync($"/api/media/{audio.Id}/content"))
        {
            Assert.Equal(HttpStatusCode.PartialContent, r.StatusCode); Assert.Equal(WavBytes()[10..30], await r.Content.ReadAsByteArrayAsync());
            Assert.Equal(10, r.Content.Headers.ContentRange!.From); Assert.Equal(29, r.Content.Headers.ContentRange.To); Assert.True(r.Headers.CacheControl?.NoStore);
            Assert.Equal("nosniff", r.Headers.GetValues("X-Content-Type-Options").Single());
        }
        client.DefaultRequestHeaders.Range = new(9999, null);
        using (var r = await client.GetAsync($"/api/media/{audio.Id}/content")) Assert.Equal(HttpStatusCode.RequestedRangeNotSatisfiable, r.StatusCode);
        using (var r = await Send("Learner", "GET", $"/api/media/{pdf.Id}/content")) { Assert.Equal(PdfBytes, await r.Content.ReadAsByteArrayAsync()); Assert.Equal("attachment", r.Content.Headers.ContentDisposition!.DispositionType); }
        using (var r = await Send("Moderator", "PUT", $"/api/admin/lessons/{lesson.Id}/media", new MediaInput(lesson.Version, [], []))) Assert.Equal(HttpStatusCode.Forbidden, r.StatusCode);
        course = await CourseStatus(course, "unpublish");
        using (var r = await client.GetAsync($"/api/media/{audio.Id}/content")) Assert.Equal(HttpStatusCode.NotFound, r.StatusCode);
        course = await CourseStatus(course, "publish"); lesson = await LessonStatus(lesson, "unpublish", "Admin");
        using (var r = await Send("Learner", "GET", $"/api/media/{pdf.Id}/content")) Assert.Equal(HttpStatusCode.NotFound, r.StatusCode);
    }
    [Fact]
    public async Task MediaPrivateUploadScopeImportIsolationAndAtomicStaleChanges()
    {
        var course = await Course(); var lesson = await Lesson(course.Id); var privatePdf = await MediaAsset("Admin"); var import = await MediaAsset(kind: "ImportFile");
        using (var r = await Send("Moderator", "GET", $"/api/admin/media/{privatePdf.Id}/content")) Assert.Equal(HttpStatusCode.NotFound, r.StatusCode);
        using (var r = await Send("Admin", "GET", $"/api/admin/media/{import.Id}/content")) Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        using (var r = await Send("Learner", "GET", $"/api/media/{import.Id}/content")) Assert.Equal(HttpStatusCode.NotFound, r.StatusCode);
        foreach (var id in new[] { privatePdf.Id, import.Id })
        {
            using var r = await Send("Moderator", "PUT", $"/api/admin/lessons/{lesson.Id}/media", new MediaInput(lesson.Version, [new(id, "PDF", null, null, 0)], []));
            await Error(r, 409, "curriculum.media_target");
        }
        var own = await MediaAsset(); var first = await SetMedia(lesson.Id, lesson.Version, own.Id);
        using (var r = await Send("Moderator", "PUT", $"/api/admin/lessons/{lesson.Id}/media", new MediaInput(lesson.Version, [], []))) await Error(r, 409, "curriculum.changed");
        using (var r = await Send("Moderator", "PUT", $"/api/admin/lessons/{lesson.Id}/media", new MediaInput(first.Version, [new(own.Id, "Bad pages", 3, 2, 0)], []))) Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        using (var r = await Send("Moderator", "GET", $"/api/admin/lessons/{lesson.Id}/media")) Assert.Single((await r.Content.ReadFromJsonAsync<LessonMediaView>())!.Documents);
        await SetMedia(lesson.Id, first.Version); // detaching does not delete or expose raw asset
        using (var r = await Send("Moderator", "GET", $"/api/admin/media/{own.Id}/content")) Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        using (var r = await Send("Moderator", "GET", "/api/admin/media")) Assert.DoesNotContain(privatePdf.Id.ToString(), await r.Content.ReadAsStringAsync());
    }
    [Fact]
    public async Task MediaKanjiPdfPublicationIsIndependentAndAudioCannotBeAttachedToKanji()
    {
        var course = await CourseStatus(await Course(kind: "Kanji"), "publish"); var lesson = await CreateKanjiLesson(course.Id);
        var character = await CreateKanji("一"); lesson = (await SetKanjiItems(lesson, character.Id)).Lesson;
        var pdf = await MediaAsset(); var audio = await MediaAsset(kind: "Audio");
        using (var r = await Send("Moderator", "PUT", $"/api/admin/kanji-lessons/{lesson.Id}/media", new MediaInput(lesson.Version, [], [new(audio.Id, "Wrong owner", null, null, 0)]))) Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        var media = await SetMedia(lesson.Id, lesson.Version, pdf.Id, kanji: true); lesson = lesson with { Version = media.Version };
        using (var r = await Send("Learner", "GET", $"/api/media/{pdf.Id}/content")) Assert.Equal(HttpStatusCode.NotFound, r.StatusCode);
        lesson = await KanjiStatus(lesson, "publish");
        using (var r = await Send("Learner", "GET", $"/api/kanji-lessons/{lesson.Id}/media")) Assert.Single((await r.Content.ReadFromJsonAsync<LessonMediaView>())!.Documents);
        using (var r = await Send("Learner", "GET", $"/api/media/{pdf.Id}/content")) Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        await KanjiStatus(lesson, "archive", "Admin");
        using (var r = await Send("Learner", "GET", $"/api/media/{pdf.Id}/content")) Assert.Equal(HttpStatusCode.NotFound, r.StatusCode);
    }
}
