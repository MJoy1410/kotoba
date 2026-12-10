using Kotoba.Domain.Curriculum;
using Kotoba.Domain.Kanji;
using Kotoba.Infrastructure.Identity;
using Kotoba.Infrastructure.Persistence;
using Kotoba.IntegrationTests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Kotoba.IntegrationTests.Curriculum;

[Collection("Identity database")]
public sealed class CourseSplitMigrationTests(KotobaApiFactory factory) : IClassFixture<KotobaApiFactory>
{
    [Fact]
    public async Task SplittingPopulatedOldSchemaPreservesIdsLinksPublicationAndHandlesSlugCollisions()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var configured = scope.ServiceProvider.GetRequiredService<KotobaDbContext>();
        Assert.Equal(KotobaApiFactory.TestDatabaseName, configured.Database.GetDbConnection().Database);
        var connection = new NpgsqlConnectionStringBuilder(configured.Database.GetConnectionString());
        var temporaryName = $"kotoba_split_{Guid.NewGuid():N}";
        await using var admin = new NpgsqlConnection(connection.ConnectionString);
        await admin.OpenAsync();
        await using (var create = new NpgsqlCommand($"CREATE DATABASE \"{temporaryName}\"", admin)) await create.ExecuteNonQueryAsync();
        try
        {
            connection.Database = temporaryName; connection.Pooling = false;
            await using var db = new KotobaDbContext(new DbContextOptionsBuilder<KotobaDbContext>().UseNpgsql(connection.ConnectionString).Options);
            var migrator = db.GetService<IMigrator>();
            await migrator.MigrateAsync("20261210094612_AddKanji");
            var now = DateTime.UtcNow;
            var user = new ApplicationUser { UserName = "migration", NormalizedUserName = "MIGRATION", Email = "migration@example.test", NormalizedEmail = "MIGRATION@EXAMPLE.TEST", DisplayName = "Migration fixture" };
            db.Users.Add(user); await db.SaveChangesAsync();
            var oldId = Guid.NewGuid(); var emptyId = Guid.NewGuid(); var collisionId = Guid.NewGuid(); var oldVersion = Guid.NewGuid();
            await InsertOldCourseAsync(db, oldId, "old-course", user.Id, oldVersion, now);
            await InsertOldCourseAsync(db, emptyId, "empty-course", user.Id, Guid.NewGuid(), now);
            await InsertOldCourseAsync(db, collisionId, "kanji-old-course", user.Id, Guid.NewGuid(), now);
            var lesson = new Lesson { CourseId = oldId, Slug = "lesson", Title = "Lesson", SortOrder = 0, Status = ContentStatus.Published, PublishedAt = now };
            var kanjiLesson = new KanjiLesson { CourseId = oldId, Slug = "kanji", Title = "Kanji", SortOrder = 25, Status = ContentStatus.Published, PublishedAt = now };
            var word = new VocabularyEntry { Surface = "日", Reading = "ひ", MeaningVi = "Ngày", PartOfSpeech = "Danh từ", JlptLevel = "N5" };
            var k = new KanjiCharacter { Character = "日", HanViet = "Nhật", MeaningVi = "Ngày", JlptLevel = "N5" };
            db.Lessons.Add(lesson); db.KanjiLessons.Add(kanjiLesson); db.VocabularyEntries.Add(word); db.KanjiCharacters.Add(k);
            db.KanjiLessonItems.Add(new() { KanjiLessonId = kanjiLesson.Id, KanjiId = k.Id, SortOrder = 0 });
            db.VocabularyKanji.Add(new() { VocabularyId = word.Id, KanjiId = k.Id });
            db.LessonVocabulary.Add(new() { LessonId = lesson.Id, VocabularyId = word.Id, SortOrder = 0 });
            await db.SaveChangesAsync(); db.ChangeTracker.Clear();
            await migrator.MigrateAsync();
            var original = await db.Courses.SingleAsync(c => c.Id == oldId);
            Assert.Equal(CourseKind.Japanese, original.Kind); Assert.Equal(ContentStatus.Published, original.Status); Assert.NotEqual(oldVersion, original.Version);
            var moved = await db.KanjiLessons.SingleAsync(l => l.Id == kanjiLesson.Id);
            Assert.NotEqual(oldId, moved.CourseId); Assert.Equal(ContentStatus.Published, moved.Status); Assert.NotEqual(kanjiLesson.Version, moved.Version);
            var separate = await db.Courses.SingleAsync(c => c.Id == moved.CourseId);
            Assert.Equal(CourseKind.Kanji, separate.Kind); Assert.Equal(ContentStatus.Published, separate.Status); Assert.NotNull(separate.PublishedAt);
            Assert.NotEqual("kanji-old-course", separate.Slug);
            Assert.Equal(oldId, (await db.Lessons.SingleAsync(l => l.Id == lesson.Id)).CourseId);
            Assert.Equal(k.Id, (await db.KanjiLessonItems.SingleAsync()).KanjiId);
            Assert.Equal(word.Id, (await db.VocabularyKanji.SingleAsync()).VocabularyId);
            Assert.Equal(ContentStatus.Draft, (await db.Courses.SingleAsync(c => c.Slug == "kanji-empty-course")).Status);
            Assert.Equal(6, await db.Courses.CountAsync());
            await migrator.MigrateAsync(); Assert.Equal(6, await db.Courses.CountAsync());
        }
        finally
        {
            await using var drop = new NpgsqlCommand($"DROP DATABASE \"{temporaryName}\" WITH (FORCE)", admin);
            await drop.ExecuteNonQueryAsync();
        }
    }

    private static Task<int> InsertOldCourseAsync(KotobaDbContext db, Guid id, string slug, Guid userId, Guid version, DateTime now)
        => db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO courses (id,slug,title,description,jlpt_level,status,sort_order,published_at,created_by,created_at,updated_at,version)
            VALUES ({id},{slug},'Tiếng Nhật N5',NULL,'N5','Published',0,{now},{userId},{now},{now},{version})
            """);
}
