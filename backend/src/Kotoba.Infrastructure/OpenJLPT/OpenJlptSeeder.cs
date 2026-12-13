using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Kotoba.Application.Authorization;
using Kotoba.Domain.Curriculum;
using Kotoba.Domain.Kanji;
using Kotoba.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Kotoba.Infrastructure.OpenJLPT;

/// <summary>
/// Imports the OpenJLPT dataset (N5-N1 vocabulary, kanji and grammar) as published Kotoba courses.
/// Ids are derived from stable OpenJLPT keys, so re-running the seed only adds what is missing
/// and never overwrites rows that editors have changed.
/// </summary>
public sealed class OpenJlptSeeder(KotobaDbContext db, IConfiguration configuration, ILogger<OpenJlptSeeder> logger)
{
    public const int VocabularyPerLesson = 50;
    public const int KanjiPerLesson = 50;
    public const int GrammarPerLesson = 20;
    public const int WordsPerKanji = 8;
    public const int ExamplesPerItem = 20;
    /// <summary>OpenJLPT has no Sino-Vietnamese readings; editors replace this placeholder later.</summary>
    public const string HanVietPlaceholder = "—";
    private const string Attribution = "Nguồn: OpenJLPT (CC BY-SA 4.0). Nghĩa và giải thích hiện bằng tiếng Anh.";

    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    public static string CourseSlug(string level, CourseKind kind)
        => $"jlpt-{level.ToLowerInvariant()}-{(kind == CourseKind.Kanji ? "kanji" : "jp")}";

    public static Guid VocabularyId(OpenJlptVocabEntry entry) => StableGuid($"vocab_{entry.Id}");

    public static Guid StableGuid(string seed)
    {
        Span<byte> hash = stackalloc byte[32];
        SHA256.HashData(Encoding.UTF8.GetBytes(seed), hash);
        return new Guid(hash[..16]);
    }

    /// <summary>
    /// Finds the dataset folder: an explicit path wins, otherwise each start directory and its parents
    /// are searched for <c>data/openjlpt</c> or <c>backend/data/openjlpt</c>.
    /// </summary>
    public static string? ResolveDataRoot(string? configuredPath, params string?[] startDirectories)
    {
        if (!string.IsNullOrWhiteSpace(configuredPath))
            return Directory.Exists(configuredPath) ? Path.GetFullPath(configuredPath) : null;

        foreach (var start in startDirectories.Where(s => !string.IsNullOrWhiteSpace(s)))
        {
            for (var dir = new DirectoryInfo(start!); dir is not null; dir = dir.Parent)
            {
                foreach (var candidate in new[] { Path.Combine(dir.FullName, "data", "openjlpt"), Path.Combine(dir.FullName, "backend", "data", "openjlpt") })
                {
                    if (Directory.Exists(Path.Combine(candidate, "vocab"))) return candidate;
                }
            }
        }
        return null;
    }

    public async Task SeedAsync(CancellationToken ct = default)
    {
        var root = ResolveDataRoot(configuration["OpenJlpt:DataPath"], AppContext.BaseDirectory, Directory.GetCurrentDirectory())
            ?? throw new InvalidOperationException("OpenJLPT data folder was not found. Set OpenJlpt:DataPath to the backend/data/openjlpt folder.");
        var creator = await (from membership in db.UserRoles
                             join role in db.Roles on membership.RoleId equals role.Id
                             where role.Name == RoleNames.Admin
                             orderby membership.UserId
                             select (Guid?)membership.UserId).FirstOrDefaultAsync(ct)
            ?? throw new InvalidOperationException("Create an administrator account (--SeedIdentity or bootstrap admin) before seeding JLPT data.");
        logger.LogInformation("Seeding OpenJLPT data from {DataRoot}", root);

        var data = new Dictionary<string, LevelData>();
        foreach (var level in JlptLevels.All)
        {
            data[level] = new(
                await LoadAsync<OpenJlptVocabEntry>(root, "vocab", level, ct),
                await LoadAsync<OpenJlptKanjiEntry>(root, "kanji", level, ct),
                await LoadAsync<OpenJlptGrammarEntry>(root, "grammar", level, ct));
        }

        // Compound words for kanji may belong to another level, so map surfaces across the whole dataset.
        var wordIds = new Dictionary<string, Guid>(StringComparer.Ordinal);
        foreach (var level in JlptLevels.All)
            foreach (var entry in data[level].Vocabulary)
                wordIds.TryAdd(entry.Word, VocabularyId(entry));

        var state = new SeedState(
            await db.VocabularyEntries.AsNoTracking().Select(v => v.Id).ToHashSetAsync(ct),
            await db.KanjiCharacters.AsNoTracking().ToDictionaryAsync(k => k.Character, k => k.Id, StringComparer.Ordinal, ct),
            await db.GrammarPoints.AsNoTracking().Select(g => g.Id).ToHashSetAsync(ct),
            (await db.VocabularyKanji.AsNoTracking().Select(x => new { x.VocabularyId, x.KanjiId }).ToArrayAsync(ct))
                .Select(x => (x.VocabularyId, x.KanjiId)).ToHashSet());

        foreach (var level in JlptLevels.All)
        {
            // One transaction per level: a failure keeps the levels that already finished.
            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            var japanese = await CourseAsync(level, CourseKind.Japanese, creator, ct);
            var kanjiCourse = await CourseAsync(level, CourseKind.Kanji, creator, ct);
            var nextLesson = await ImportVocabularyAsync(japanese, level, data[level].Vocabulary, state, ct);
            await ImportGrammarAsync(japanese, level, data[level].Grammar, nextLesson, state, ct);
            await ImportKanjiAsync(kanjiCourse, level, data[level].Kanji, wordIds, state, ct);
            await transaction.CommitAsync(ct);
            db.ChangeTracker.Clear();
            logger.LogInformation("JLPT {Level}: {Vocabulary} words, {Kanji} kanji, {Grammar} grammar points processed.",
                level, data[level].Vocabulary.Length, data[level].Kanji.Length, data[level].Grammar.Length);
        }
    }

    private async Task<Guid> CourseAsync(string level, CourseKind kind, Guid creator, CancellationToken ct)
    {
        var slug = CourseSlug(level, kind);
        var existing = await db.Courses.AsNoTracking().Where(c => c.Slug == slug).Select(c => (Guid?)c.Id).SingleOrDefaultAsync(ct);
        if (existing is { } id) return id;

        var kanji = kind == CourseKind.Kanji;
        var course = new Course
        {
            Id = StableGuid(slug),
            Slug = slug,
            Title = kanji ? $"JLPT {level} — Kanji" : $"JLPT {level} — Từ vựng & Ngữ pháp",
            Description = (kanji ? $"Chữ Hán trình độ JLPT {level}." : $"Từ vựng và ngữ pháp trình độ JLPT {level}.") + " " + Attribution,
            JlptLevel = level,
            Kind = kind,
            Status = ContentStatus.Published,
            SortOrder = 1000 + JlptLevels.All.ToList().IndexOf(level) * 10 + (kanji ? 1 : 0),
            PublishedAt = DateTime.UtcNow,
            CreatedBy = creator
        };
        db.Courses.Add(course);
        await db.SaveChangesAsync(ct);
        return course.Id;
    }

    private async Task<Lesson> LessonAsync(Guid courseId, string slug, string title, string summary, int sortOrder, CancellationToken ct)
    {
        var lesson = await db.Lessons.AsNoTracking().SingleOrDefaultAsync(l => l.CourseId == courseId && l.Slug == slug, ct);
        if (lesson is not null) return lesson;

        lesson = new Lesson
        {
            Id = StableGuid($"lesson_{courseId}_{slug}"),
            CourseId = courseId,
            Slug = slug,
            Title = title,
            Summary = summary,
            Status = ContentStatus.Published,
            SortOrder = sortOrder,
            PublishedAt = DateTime.UtcNow
        };
        db.Lessons.Add(lesson);
        return lesson;
    }

    /// <summary>Imports words in lessons of <see cref="VocabularyPerLesson"/>; returns the next free lesson order.</summary>
    private async Task<int> ImportVocabularyAsync(Guid courseId, string level, OpenJlptVocabEntry[] entries, SeedState state, CancellationToken ct)
    {
        var lessonNumber = 0;
        foreach (var chunk in entries.Chunk(VocabularyPerLesson))
        {
            lessonNumber++;
            var lesson = await LessonAsync(courseId, $"jlpt-{level.ToLowerInvariant()}-vocab-{lessonNumber}",
                $"{level} · Từ vựng {lessonNumber}", $"Từ vựng JLPT {level}, phần {lessonNumber}.", lessonNumber, ct);
            var links = await db.LessonVocabulary.AsNoTracking().Where(l => l.LessonId == lesson.Id)
                .Select(l => new { l.VocabularyId, l.SortOrder }).ToArrayAsync(ct);
            var linked = links.Select(l => l.VocabularyId).ToHashSet();
            var usedOrders = links.Select(l => l.SortOrder).ToHashSet();
            var nextOrder = links.Length == 0 ? 0 : links.Max(l => l.SortOrder) + 1;

            for (var i = 0; i < chunk.Length; i++)
            {
                var entry = chunk[i];
                var meaning = OpenJlptText.Join(entry.Meanings, 4000);
                var reading = OpenJlptText.Clip(entry.Reading, 200);
                var surface = OpenJlptText.Clip(entry.Word, 120);
                if (surface.Length == 0 || reading.Length == 0 || meaning.Length == 0)
                {
                    logger.LogWarning("Skipping OpenJLPT word {Id}: surface, reading or meaning is empty.", entry.Id);
                    continue;
                }

                var id = VocabularyId(entry);
                if (state.Vocabulary.Add(id))
                {
                    db.VocabularyEntries.Add(new VocabularyEntry
                    {
                        Id = id,
                        Surface = surface,
                        Reading = reading,
                        MeaningVi = meaning,
                        PartOfSpeech = OpenJlptText.PartOfSpeech(entry.Pos),
                        JlptLevel = level,
                        UsageNote = entry.OtherForms is { Length: > 0 } ? OpenJlptText.Join(entry.OtherForms, 4000, "、") : null
                    });
                    var examples = (entry.Examples ?? []).Where(e => !string.IsNullOrWhiteSpace(e.Ja) && !string.IsNullOrWhiteSpace(e.En)).Take(ExamplesPerItem).ToArray();
                    for (var e = 0; e < examples.Length; e++)
                    {
                        var exampleId = StableGuid($"vex_{entry.Id}_{e}");
                        var parsed = AddExample(examples[e], exampleId, isGrammar: false, surface, id);
                        db.VocabularyExamples.Add(new VocabularyExample
                        {
                            Id = exampleId,
                            VocabularyId = id,
                            SentenceJa = OpenJlptText.Clip(examples[e].Ja, 2000),
                            Reading = parsed,
                            TranslationVi = OpenJlptText.Clip(examples[e].En, 2000),
                            SortOrder = e
                        });
                    }
                }

                if (linked.Add(id))
                {
                    var order = usedOrders.Contains(i) ? nextOrder++ : i;
                    usedOrders.Add(order);
                    db.LessonVocabulary.Add(new LessonVocabulary { LessonId = lesson.Id, VocabularyId = id, SortOrder = order });
                }
            }
            await SaveAsync(ct);
        }
        return lessonNumber + 1;
    }

    private async Task ImportGrammarAsync(Guid courseId, string level, OpenJlptGrammarEntry[] entries, int firstLessonOrder, SeedState state, CancellationToken ct)
    {
        var lessonNumber = 0;
        foreach (var chunk in entries.Chunk(GrammarPerLesson))
        {
            lessonNumber++;
            var lesson = await LessonAsync(courseId, $"jlpt-{level.ToLowerInvariant()}-grammar-{lessonNumber}",
                $"{level} · Ngữ pháp {lessonNumber}", $"Ngữ pháp JLPT {level}, phần {lessonNumber}.", firstLessonOrder + lessonNumber - 1, ct);
            var usedOrders = (await db.GrammarPoints.AsNoTracking().Where(g => g.LessonId == lesson.Id).Select(g => g.SortOrder).ToArrayAsync(ct)).ToHashSet();
            var nextOrder = usedOrders.Count == 0 ? 0 : usedOrders.Max() + 1;

            for (var i = 0; i < chunk.Length; i++)
            {
                var entry = chunk[i];
                var id = StableGuid($"grammar_{entry.Id}");
                var pattern = OpenJlptText.Clip(entry.Pattern, 2000);
                var explanation = Explanation(entry);
                if (pattern.Length == 0 || explanation.Length == 0 || !state.Grammar.Add(id)) continue;

                var order = usedOrders.Contains(i) ? nextOrder++ : i;
                usedOrders.Add(order);
                db.GrammarPoints.Add(new GrammarPoint
                {
                    Id = id,
                    LessonId = lesson.Id,
                    Title = OpenJlptText.Clip(entry.Pattern, 200),
                    Pattern = pattern,
                    ExplanationVi = explanation,
                    SortOrder = order
                });
                var examples = (entry.Examples ?? []).Where(e => !string.IsNullOrWhiteSpace(e.Ja) && !string.IsNullOrWhiteSpace(e.En)).Take(ExamplesPerItem).ToArray();
                for (var e = 0; e < examples.Length; e++)
                {
                    var exampleId = StableGuid($"gex_{entry.Id}_{e}");
                    var reading = AddExample(examples[e], exampleId, isGrammar: true, surface: null, vocabularyId: null);
                    db.GrammarExamples.Add(new GrammarExample
                    {
                        Id = exampleId,
                        GrammarPointId = id,
                        SentenceJa = OpenJlptText.Clip(examples[e].Ja, 2000),
                        Reading = reading,
                        TranslationVi = OpenJlptText.Clip(examples[e].En, 2000),
                        SortOrder = e
                    });
                }
            }
            await SaveAsync(ct);
        }
    }

    private async Task ImportKanjiAsync(Guid courseId, string level, OpenJlptKanjiEntry[] entries, IReadOnlyDictionary<string, Guid> wordIds,
        SeedState state, CancellationToken ct)
    {
        var lessonNumber = 0;
        foreach (var chunk in entries.Chunk(KanjiPerLesson))
        {
            lessonNumber++;
            var lesson = await KanjiLessonAsync(courseId, $"jlpt-{level.ToLowerInvariant()}-kanji-{lessonNumber}",
                $"{level} · Kanji {lessonNumber}", $"Chữ Hán JLPT {level}, phần {lessonNumber}.", lessonNumber, ct);
            var items = await db.KanjiLessonItems.AsNoTracking().Where(i => i.KanjiLessonId == lesson.Id)
                .Select(i => new { i.KanjiId, i.SortOrder }).ToArrayAsync(ct);
            var inLesson = items.Select(i => i.KanjiId).ToHashSet();
            var usedOrders = items.Select(i => i.SortOrder).ToHashSet();
            var nextOrder = items.Length == 0 ? 0 : items.Max(i => i.SortOrder) + 1;
            // Compounds are only added for kanji that have none yet, so editor changes are never duplicated.
            var kanjiWithWords = (await db.KanjiLessonVocabulary.AsNoTracking().Where(v => v.KanjiLessonId == lesson.Id)
                .Select(v => v.KanjiId).Distinct().ToArrayAsync(ct)).ToHashSet();

            for (var i = 0; i < chunk.Length; i++)
            {
                var entry = chunk[i];
                var character = entry.Character.Trim().Normalize(NormalizationForm.FormC);
                var meaning = OpenJlptText.Join(entry.Meanings, 4000);
                if (character.EnumerateRunes().Count() != 1 || meaning.Length == 0)
                {
                    logger.LogWarning("Skipping OpenJLPT kanji {Character}: invalid character or empty meaning.", entry.Character);
                    continue;
                }

                // Reuse an existing (possibly curated) kanji instead of overwriting it.
                if (!state.Kanji.TryGetValue(character, out var kanjiId))
                {
                    kanjiId = StableGuid($"kanji_{character}");
                    state.Kanji[character] = kanjiId;
                    db.KanjiCharacters.Add(new KanjiCharacter
                    {
                        Id = kanjiId,
                        Character = character,
                        HanViet = HanVietPlaceholder,
                        MeaningVi = meaning,
                        OnReadings = OpenJlptText.Readings(entry.Onyomi),
                        KunReadings = OpenJlptText.Readings(entry.Kunyomi),
                        StrokeCount = entry.Strokes is >= 1 and <= 64 ? entry.Strokes : null,
                        JlptLevel = level
                    });
                }

                if (inLesson.Add(kanjiId))
                {
                    var order = usedOrders.Contains(i) ? nextOrder++ : i;
                    usedOrders.Add(order);
                    db.KanjiLessonItems.Add(new KanjiLessonItem { KanjiLessonId = lesson.Id, KanjiId = kanjiId, SortOrder = order });
                }

                if (!kanjiWithWords.Add(kanjiId)) continue;
                var wordOrder = 0;
                foreach (var word in (entry.Words ?? []).Where(w => w.Contains(character, StringComparison.Ordinal)).Distinct(StringComparer.Ordinal))
                {
                    if (wordOrder >= WordsPerKanji) break;
                    if (!wordIds.TryGetValue(word, out var vocabularyId) || !state.Vocabulary.Contains(vocabularyId)) continue;
                    if (state.VocabularyKanji.Add((vocabularyId, kanjiId)))
                        db.VocabularyKanji.Add(new VocabularyKanji { VocabularyId = vocabularyId, KanjiId = kanjiId });
                    db.KanjiLessonVocabulary.Add(new KanjiLessonVocabulary { KanjiLessonId = lesson.Id, KanjiId = kanjiId, VocabularyId = vocabularyId, SortOrder = wordOrder++ });
                }
            }
            await SaveAsync(ct);
        }
    }

    private async Task<KanjiLesson> KanjiLessonAsync(Guid courseId, string slug, string title, string description, int sortOrder, CancellationToken ct)
    {
        var lesson = await db.KanjiLessons.AsNoTracking().SingleOrDefaultAsync(l => l.CourseId == courseId && l.Slug == slug, ct);
        if (lesson is not null) return lesson;

        lesson = new KanjiLesson
        {
            Id = StableGuid($"kanji_lesson_{courseId}_{slug}"),
            CourseId = courseId,
            Slug = slug,
            Title = title,
            Description = description,
            Status = ContentStatus.Published,
            SortOrder = sortOrder,
            PublishedAt = DateTime.UtcNow
        };
        db.KanjiLessons.Add(lesson);
        return lesson;
    }

    /// <summary>Adds ruby annotations for an example and returns its full-sentence reading.</summary>
    private string AddExample(OpenJlptExample example, Guid exampleId, bool isGrammar, string? surface, Guid? vocabularyId)
    {
        var parsed = OpenJlptText.ParseFurigana(example.Furigana, example.Ja);
        for (var s = 0; s < parsed.Segments.Count; s++)
        {
            var segment = parsed.Segments[s];
            db.ExampleAnnotations.Add(new ExampleAnnotation
            {
                Id = StableGuid($"{(isGrammar ? "gann" : "vann")}_{exampleId}_{s}"),
                VocabularyExampleId = isGrammar ? null : exampleId,
                GrammarExampleId = isGrammar ? exampleId : null,
                SortOrder = s,
                Text = segment.Text,
                Reading = segment.Reading,
                VocabularyId = surface is not null && segment.Text == surface ? vocabularyId : null
            });
        }
        return OpenJlptText.Clip(parsed.Reading, 2000);
    }

    private static string Explanation(OpenJlptGrammarEntry entry)
    {
        var parts = new List<string>();
        if (!string.IsNullOrWhiteSpace(entry.Meaning)) parts.Add(entry.Meaning.Trim());
        if (!string.IsNullOrWhiteSpace(entry.Formation)) parts.Add($"Cấu trúc: {entry.Formation.Trim()}");
        if (!string.IsNullOrWhiteSpace(entry.Notes)) parts.Add($"Ghi chú: {entry.Notes.Trim()}");
        return OpenJlptText.Clip(string.Join("\n\n", parts), 12000);
    }

    private async Task SaveAsync(CancellationToken ct)
    {
        await db.SaveChangesAsync(ct);
        db.ChangeTracker.Clear();
    }

    private static async Task<T[]> LoadAsync<T>(string root, string kind, string level, CancellationToken ct)
    {
        var path = Path.Combine(root, kind, $"{level.ToLowerInvariant()}.json");
        if (!File.Exists(path)) throw new FileNotFoundException($"OpenJLPT data file is missing: {path}", path);
        await using var stream = File.OpenRead(path);
        return await JsonSerializer.DeserializeAsync<T[]>(stream, JsonOptions, ct) ?? [];
    }

    private sealed record LevelData(OpenJlptVocabEntry[] Vocabulary, OpenJlptKanjiEntry[] Kanji, OpenJlptGrammarEntry[] Grammar);

    private sealed record SeedState(HashSet<Guid> Vocabulary, Dictionary<string, Guid> Kanji, HashSet<Guid> Grammar, HashSet<(Guid VocabularyId, Guid KanjiId)> VocabularyKanji);
}
