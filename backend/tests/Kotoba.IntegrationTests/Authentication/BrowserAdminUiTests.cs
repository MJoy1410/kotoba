using System.Net;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using Kotoba.Application.Authorization;
using Kotoba.Infrastructure.Identity;
using Kotoba.Infrastructure.Persistence;
using Kotoba.IntegrationTests.Fixtures;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Kotoba.IntegrationTests.Authentication;

[Collection("Identity database")]
public sealed class BrowserAdminUiTests
{
    [Fact]
    [Trait("Category", "Browser")]
    public async Task RealPersonalLearningUiPersistsNotesProgressAndConflictsAcrossTabsAndAccounts()
        => await RunAsync("tests/personal-learning-ui-smoke.mjs", "Personal learning UI checks passed", "kot17-live");

    [Fact]
    [Trait("Category", "Browser")]
    public async Task RealAdminUiEnforcesRolesAndConfirmsChangesAndConflicts()
        => await RunAsync("tests/admin-ui-smoke.mjs", "Admin UI checks passed", "kot08-admin");

    [Fact]
    [Trait("Category", "Browser")]
    public async Task RealCurriculumUiPublishesAndControlsLearnerVisibility()
        => await RunAsync("tests/curriculum-ui-smoke.mjs", "Curriculum UI checks passed", "kot10-ui");

    [Fact]
    [Trait("Category", "Browser")]
    public async Task RealLessonContentUiEditsAnnotationsAndEnforcesSharedPermissions()
        => await RunAsync("tests/lesson-content-ui-smoke.mjs", "Lesson content UI checks passed", "kot11-ui");

    [Fact]
    [Trait("Category", "Browser")]
    public async Task RealLearnerUiReadsPublishedSourceWithFuriganaAndLookup()
        => await RunAsync("tests/learning-ui-smoke.mjs", "Learning UI checks passed", "kot12-ui");

    [Fact]
    [Trait("Category", "Browser")]
    public async Task RealKanjiUiPublishesAndLinksVocabularyBothWays()
        => await RunAsync("tests/kanji-ui-smoke.mjs", "Kanji UI checks passed", "kot14-live");

    [Fact]
    [Trait("Category", "Browser")]
    public async Task RealMediaUiUploadsAndProtectsFilesAndRange()
        => await RunAsync("tests/media-ui-smoke.mjs", "Media UI checks passed", "kot15-live");

    private async Task RunAsync(string script, string expected, string artifactFolder)
    {
        var root = GoogleProviderFixture.Root;
        var frontend = Path.Combine(root, "frontend");
        using var pem = X509Certificate2.CreateFromPemFile(Path.Combine(frontend, ".certs/localhost.pem"), Path.Combine(frontend, ".certs/localhost.key"));
        using var certificate = X509CertificateLoader.LoadPkcs12(pem.Export(X509ContentType.Pfx), null);
        await using var original = new KotobaApiFactory();
        await using var factory = original.WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_, config) => config
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Web:AllowedOrigins:0"] = "https://localhost:5174" })));
        factory.UseKestrel(options => options.Listen(IPAddress.Loopback, 0, listen => listen.UseHttps(certificate)));
        using var client = factory.CreateClient();
        var api = $"https://localhost:{client.BaseAddress!.Port}";
        var suffix = Guid.NewGuid().ToString("N");
        var password = $"browser-admin-test-{Guid.NewGuid():N}";
        var ids = new List<Guid>();
        try
        {
            await using (var scope = factory.Services.CreateAsyncScope())
            {
                await Context(scope.ServiceProvider).Database.MigrateAsync();
                await scope.ServiceProvider.GetRequiredService<IdentitySeeder>().SeedAsync();
                var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
                foreach (var role in new[] { RoleNames.Admin, RoleNames.Learner, RoleNames.Moderator })
                {
                    var email = $"AdminUi-{role}-{suffix}@example.test";
                    var user = new ApplicationUser { Email = email, UserName = email, DisplayName = $"Bạn học {role}" };
                    Assert.True((await users.CreateAsync(user, password)).Succeeded);
                    ids.Add(user.Id);
                    Assert.True((await users.AddToRoleAsync(user, role)).Succeeded);
                }
            }
            using var vite = BrowserSessionTests.StartNodeWithEnvironment(frontend, new Dictionary<string, string> { ["VITE_API_ORIGIN"] = api }, "node_modules/vite/bin/vite.js", "--port", "5174", "--bypass-lock");
            var viteOutput = vite.StandardOutput.ReadToEndAsync();
            var viteError = vite.StandardError.ReadToEndAsync();
            try
            {
                await BrowserSessionTests.WaitForFrontendAsync(vite, viteError);
                using var browser = BrowserSessionTests.StartNodeWithEnvironment(frontend,
                    new Dictionary<string, string> { ["NODE_EXTRA_CA_CERTS"] = Path.Combine(frontend, ".certs/localhost.pem") }, script);
                var output = browser.StandardOutput.ReadToEndAsync();
                var errors = browser.StandardError.ReadToEndAsync();
                await browser.StandardInput.WriteAsync(JsonSerializer.Serialize(new { api, origin = "https://localhost:5174", suffix, password, ids,
                    artifacts = Path.Combine(root, "output", artifactFolder) }));
                browser.StandardInput.Close();
                using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(120));
                try { await browser.WaitForExitAsync(timeout.Token); }
                finally { if (!browser.HasExited) browser.Kill(entireProcessTree: true); }
                var failure = System.Text.RegularExpressions.Regex.Replace(await errors, @"(?im)^.*(?:cookie:|authorization:).*$", "[credential header redacted]");
                Assert.True(browser.ExitCode == 0, $"Admin UI checks failed: {failure}");
                Assert.Contains(expected, await output);
            }
            finally
            {
                if (!vite.HasExited) vite.Kill(entireProcessTree: true);
                await vite.WaitForExitAsync();
                _ = await viteOutput;
                _ = await viteError;
            }
        }
        finally
        {
            await using var scope = factory.Services.CreateAsyncScope();
            var db = Context(scope.ServiceProvider);
            var courseIds = db.Courses.Where(c => ids.Contains(c.CreatedBy)).Select(c => c.Id);
            var vocabularyIds = db.VocabularyEntries.Where(v => v.UsageNote == $"BrowserContent-{suffix}").Select(v => v.Id);
            var lessonIds = db.Lessons.Where(l => courseIds.Contains(l.CourseId)).Select(l => l.Id);
            var kanjiIds = db.KanjiCharacters.Where(k => k.Mnemonic == $"BrowserKanji-{suffix}").Select(k => k.Id);
            var kanjiLessonIds = db.KanjiLessons.Where(l => courseIds.Contains(l.CourseId)).Select(l => l.Id);
            var media = await db.MediaAssets.Where(a => ids.Contains(a.UploadedBy)).ToArrayAsync();
            await db.DocumentAttachments.Where(d => d.LessonId != null && lessonIds.Contains(d.LessonId.Value) || d.KanjiLessonId != null && kanjiLessonIds.Contains(d.KanjiLessonId.Value)).ExecuteDeleteAsync();
            await db.LessonAudioTracks.Where(a => lessonIds.Contains(a.LessonId)).ExecuteDeleteAsync();
            await db.MediaAssets.Where(a => ids.Contains(a.UploadedBy)).ExecuteDeleteAsync();
            var mediaFiles = scope.ServiceProvider.GetRequiredService<Kotoba.Application.Media.IMediaFiles>();
            foreach (var asset in media) mediaFiles.Remove(asset.StorageKey);
            await db.UserLessonNotes.Where(p => lessonIds.Contains(p.LessonId)).ExecuteDeleteAsync();
        await db.UserLessonProgress.Where(p => lessonIds.Contains(p.LessonId)).ExecuteDeleteAsync();
        await db.UserKanjiLessonNotes.Where(p => kanjiLessonIds.Contains(p.KanjiLessonId)).ExecuteDeleteAsync();
        await db.UserKanjiLessonProgress.Where(p => kanjiLessonIds.Contains(p.KanjiLessonId)).ExecuteDeleteAsync();
        await db.KanjiLessonItems.Where(i => kanjiLessonIds.Contains(i.KanjiLessonId)).ExecuteDeleteAsync();
            await db.KanjiLessons.Where(l => courseIds.Contains(l.CourseId)).ExecuteDeleteAsync();
            await db.VocabularyKanji.Where(l => kanjiIds.Contains(l.KanjiId) || vocabularyIds.Contains(l.VocabularyId)).ExecuteDeleteAsync();
            await db.KanjiCharacters.Where(k => kanjiIds.Contains(k.Id)).ExecuteDeleteAsync();
            var grammarIds = db.GrammarPoints.Where(g => lessonIds.Contains(g.LessonId)).Select(g => g.Id);
            var grammarExamples = db.GrammarExamples.Where(e => grammarIds.Contains(e.GrammarPointId)).Select(e => e.Id);
            var vocabularyExamples = db.VocabularyExamples.Where(e => vocabularyIds.Contains(e.VocabularyId)).Select(e => e.Id);
            await db.ExampleAnnotations.Where(a => a.GrammarExampleId.HasValue && grammarExamples.Contains(a.GrammarExampleId.Value) || a.VocabularyExampleId.HasValue && vocabularyExamples.Contains(a.VocabularyExampleId.Value)).ExecuteDeleteAsync();
            await db.GrammarExamples.Where(e => grammarIds.Contains(e.GrammarPointId)).ExecuteDeleteAsync();
            await db.GrammarPoints.Where(g => lessonIds.Contains(g.LessonId)).ExecuteDeleteAsync();
            await db.LessonVocabulary.Where(l => lessonIds.Contains(l.LessonId)).ExecuteDeleteAsync();
            await db.VocabularyExamples.Where(e => vocabularyIds.Contains(e.VocabularyId)).ExecuteDeleteAsync();
            await db.VocabularyEntries.Where(v => vocabularyIds.Contains(v.Id)).ExecuteDeleteAsync();
            await db.Lessons.Where(l => courseIds.Contains(l.CourseId)).ExecuteDeleteAsync();
            await db.Courses.Where(c => ids.Contains(c.CreatedBy)).ExecuteDeleteAsync();
            await db.RefreshTokens.Where(token => ids.Contains(token.UserId)).ExecuteDeleteAsync();
            await db.Users.Where(user => ids.Contains(user.Id)).ExecuteDeleteAsync();
        }
    }
    private static KotobaDbContext Context(IServiceProvider services)
    {
        var db = services.GetRequiredService<KotobaDbContext>();
        Assert.Equal(KotobaApiFactory.TestDatabaseName, db.Database.GetDbConnection().Database);
        return db;
    }
}
