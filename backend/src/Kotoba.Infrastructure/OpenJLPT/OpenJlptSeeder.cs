using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using Kotoba.Domain.Curriculum;
using Kotoba.Domain.Kanji;
using Kotoba.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Kotoba.Infrastructure.OpenJLPT;

public sealed class OpenJlptSeeder
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    private static readonly string[] JlptLevels = ["N5", "N4", "N3", "N2", "N1"];

    private static readonly IReadOnlyDictionary<string, int> LevelOrder = new Dictionary<string, int>
    {
        ["N5"] = 1, ["N4"] = 2, ["N3"] = 3, ["N2"] = 4, ["N1"] = 5
    };

    private static readonly IReadOnlyDictionary<string, string> PosMap = new Dictionary<string, string>
    {
        ["v5u"] = "Verb", ["v5k"] = "Verb", ["v5g"] = "Verb", ["v5s"] = "Verb", ["v5t"] = "Verb",
        ["v5n"] = "Verb", ["v5b"] = "Verb", ["v5m"] = "Verb", ["v5r"] = "Verb", ["v5r-i"] = "Verb",
        ["v5k-s"] = "Verb", ["v5u-s"] = "Verb", ["v5aru"] = "Verb", ["v1"] = "Verb", ["v1-s"] = "Verb",
        ["vk"] = "Verb", ["vs"] = "Verb", ["vs-i"] = "Verb", ["vs-s"] = "Verb", ["vz"] = "Verb",
        ["adj-i"] = "Adj", ["adj-ix"] = "Adj", ["adj-na"] = "Adj", ["adj-nari"] = "Adj",
        ["adj-no"] = "Adj", ["adj-pn"] = "Adj", ["adj-t"] = "Adj", ["adj-f"] = "Adj",
        ["n"] = "Noun", ["n-pref"] = "Noun", ["n-suf"] = "Noun",
        ["adv"] = "Adv", ["adv-to"] = "Adv",
        ["num"] = "Num", ["pn"] = "Pronoun",
        ["conj"] = "Conj", ["int"] = "Int", ["prt"] = "Particle",
        ["pref"] = "Prefix", ["suf"] = "Suffix",
        ["aux"] = "Aux", ["aux-v"] = "Aux", ["aux-adj"] = "Aux",
        ["exp"] = "Expression", ["ctr"] = "Counter",
        ["vi"] = "Intransitive", ["vt"] = "Transitive"
    };

    private readonly KotobaDbContext _db;
    private readonly ILogger<OpenJlptSeeder> _logger;
    private readonly string _dataRoot;

    public OpenJlptSeeder(KotobaDbContext db, ILogger<OpenJlptSeeder> logger)
    {
        _db = db;
        _logger = logger;
        _dataRoot = Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "data", "openjlpt");
    }

    public async Task SeedAsync(CancellationToken ct = default)
    {
        _logger.LogInformation("Starting OpenJLPT data seed from {DataRoot}", _dataRoot);

        await using var transaction = await _db.Database.BeginTransactionAsync(ct);

        try
        {
            foreach (var level in JlptLevels)
            {
                await SeedLevelAsync(level, ct);
            }

            await transaction.CommitAsync(ct);
            _logger.LogInformation("OpenJLPT data seed completed successfully.");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "OpenJLPT data seed failed.");
            throw;
        }
    }

    private async Task SeedLevelAsync(string level, CancellationToken ct)
    {
        _logger.LogInformation("Seeding JLPT {Level}...", level);

        var jpCourse = await GetOrCreateCourseAsync($"jlpt-{level.ToLowerInvariant()}-jp",
            $"JLPT {level} - Tu vung & Ngu phap",
            $"Tu vung va ngu phap trinh do JLPT {level}",
            level, CourseKind.Japanese, ct);

        var kanjiCourse = await GetOrCreateCourseAsync($"jlpt-{level.ToLowerInvariant()}-kanji",
            $"JLPT {level} - Kanji",
            $"Chu Han (Kanji) trinh do JLPT {level}",
            level, CourseKind.Kanji, ct);

        var vocabEntries = await LoadJsonAsync<OpenJlptVocabEntry[]>($"vocab/{level.ToLowerInvariant()}.json", ct);
        if (vocabEntries is { Length: > 0 })
        {
            await ImportVocabularyAsync(jpCourse.Id, level, vocabEntries, ct);
        }

        var kanjiEntries = await LoadJsonAsync<OpenJlptKanjiEntry[]>($"kanji/{level.ToLowerInvariant()}.json", ct);
        if (kanjiEntries is { Length: > 0 })
        {
            await ImportKanjiAsync(kanjiCourse.Id, level, kanjiEntries, ct);
        }

        var grammarEntries = await LoadJsonAsync<OpenJlptGrammarEntry[]>($"grammar/{level.ToLowerInvariant()}.json", ct);
        if (grammarEntries is { Length: > 0 })
        {
            await ImportGrammarAsync(jpCourse.Id, level, grammarEntries, ct);
        }

        _logger.LogInformation("JLPT {Level} seeding complete.", level);
    }

    private async Task<Course> GetOrCreateCourseAsync(string slug, string title, string description,
        string jlptLevel, CourseKind kind, CancellationToken ct)
    {
        var course = await _db.Courses.AsTracking()
            .SingleOrDefaultAsync(c => c.Slug == slug, ct);

        if (course is not null)
        {
            _logger.LogDebug("Course {Slug} already exists.", slug);
            return course;
        }

        course = new Course
        {
            Id = StableGuid(slug),
            Slug = slug,
            Title = title,
            Description = description,
            JlptLevel = jlptLevel,
            Kind = kind,
            Status = ContentStatus.Published,
            SortOrder = LevelOrder.GetValueOrDefault(jlptLevel, 99) * (kind == CourseKind.Kanji ? 10 : 1),
            PublishedAt = DateTime.UtcNow,
            CreatedBy = Guid.Empty
        };

        _db.Courses.Add(course);
        await _db.SaveChangesAsync(ct);
        _logger.LogInformation("Created course: {Title} ({Slug})", title, slug);

        return course;
    }

    private async Task ImportVocabularyAsync(Guid courseId, string level, OpenJlptVocabEntry[] entries, CancellationToken ct)
    {
        var existingIds = await _db.VocabularyEntries.AsNoTracking()
            .Where(v => v.JlptLevel == level)
            .Select(v => v.Id)
            .ToHashSetAsync(ct);

        var chunkSize = 50;
        var lessonIndex = 1;

        for (var i = 0; i < entries.Length; i += chunkSize)
        {
            var chunk = entries.Skip(i).Take(chunkSize).ToArray();
            var lessonSlug = $"jlpt-{level.ToLowerInvariant()}-vocab-{lessonIndex}";
            var lessonTitle = $"{level} - Tu vung {lessonIndex}";

            var lesson = await GetOrCreateLessonAsync(courseId, lessonSlug, lessonTitle,
                $"Tu vung JLPT {level} - bai {lessonIndex}", lessonIndex, ct);

            foreach (var entry in chunk)
            {
                var id = StableGuid($"vocab_{entry.Id}");
                if (existingIds.Contains(id))
                {
                    await EnsureVocabularyLinkAsync(lesson.Id, id, ct);
                    continue;
                }

                var surface = entry.Word;
                var reading = entry.Reading;
                var pos = SimplifyPos(entry.Pos);
                var meaning = string.Join("; ", entry.Meanings);

                var vocab = new VocabularyEntry
                {
                    Id = id,
                    Surface = surface,
                    Reading = reading,
                    MeaningVi = meaning,
                    PartOfSpeech = pos,
                    JlptLevel = level,
                    UsageNote = null,
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow
                };

                _db.VocabularyEntries.Add(vocab);
                existingIds.Add(id);

                if (entry.Examples is { Length: > 0 })
                {
                    foreach (var (example, idx) in entry.Examples.Select((e, i) => (e, i)))
                    {
                        var exampleId = StableGuid($"vex_{entry.Id}_{idx}");
                        _db.VocabularyExamples.Add(new VocabularyExample
                        {
                            Id = exampleId,
                            VocabularyId = id,
                            SentenceJa = example.Ja,
                            Reading = example.Furigana ?? example.Ja,
                            TranslationVi = example.En,
                            SortOrder = idx
                        });
                    }
                }

                _db.LessonVocabulary.Add(new LessonVocabulary
                {
                    LessonId = lesson.Id,
                    VocabularyId = id,
                    SortOrder = i + Array.IndexOf(chunk, entry)
                });
            }

            await _db.SaveChangesAsync(ct);
            _logger.LogDebug("Imported {Count} vocabulary items for {LessonTitle}", chunk.Length, lessonTitle);
            lessonIndex++;
        }

        _logger.LogInformation("Imported {Total} vocabulary items for JLPT {Level}", entries.Length, level);
    }

    private async Task ImportKanjiAsync(Guid courseId, string level, OpenJlptKanjiEntry[] entries, CancellationToken ct)
    {
        var existingIds = await _db.KanjiCharacters.AsNoTracking()
            .Where(k => k.JlptLevel == level)
            .Select(k => k.Id)
            .ToHashSetAsync(ct);

        var lessonSlug = $"jlpt-{level.ToLowerInvariant()}-kanji-all";
        var lessonTitle = $"{level} - Kanji";

        var lesson = await GetOrCreateKanjiLessonAsync(courseId, lessonSlug, lessonTitle,
            $"Chu Han trinh do JLPT {level}", 1, ct);

        var existingLessonItemIds = await _db.KanjiLessonItems.AsNoTracking()
            .Where(i => i.KanjiLessonId == lesson.Id)
            .Select(i => i.KanjiId)
            .ToHashSetAsync(ct);

        foreach (var (entry, idx) in entries.Select((e, i) => (e, i)))
        {
            var id = StableGuid($"kanji_{entry.Character}");
            if (!existingIds.Contains(id))
            {
                var kanji = new KanjiCharacter
                {
                    Id = id,
                    Character = entry.Character,
                    HanViet = "",
                    MeaningVi = string.Join("; ", entry.Meanings),
                    OnReadings = entry.Onyomi,
                    KunReadings = entry.Kunyomi,
                    StrokeCount = entry.Strokes,
                    Mnemonic = null,
                    JlptLevel = level,
                    CreatedAt = DateTime.UtcNow,
                    UpdatedAt = DateTime.UtcNow
                };

                _db.KanjiCharacters.Add(kanji);
                existingIds.Add(id);
            }

            if (!existingLessonItemIds.Contains(id))
            {
                _db.KanjiLessonItems.Add(new KanjiLessonItem
                {
                    KanjiLessonId = lesson.Id,
                    KanjiId = id,
                    SortOrder = idx
                });
                existingLessonItemIds.Add(id);
            }

            if (entry.Words is { Length: > 0 })
            {
                foreach (var word in entry.Words)
                {
                    var vocabEntry = await _db.VocabularyEntries.AsTracking()
                        .SingleOrDefaultAsync(v => v.Surface == word && v.JlptLevel == level, ct);
                    if (vocabEntry is not null && !await _db.VocabularyKanji.AnyAsync(vk => vk.VocabularyId == vocabEntry.Id && vk.KanjiId == id, ct))
                    {
                        _db.VocabularyKanji.Add(new VocabularyKanji
                        {
                            VocabularyId = vocabEntry.Id,
                            KanjiId = id
                        });
                    }
                }
            }
        }

        await _db.SaveChangesAsync(ct);
        _logger.LogInformation("Imported {Total} kanji characters for JLPT {Level}", entries.Length, level);
    }

    private async Task ImportGrammarAsync(Guid courseId, string level, OpenJlptGrammarEntry[] entries, CancellationToken ct)
    {
        var lessonSlug = $"jlpt-{level.ToLowerInvariant()}-grammar";
        var lessonTitle = $"{level} - Ngu phap";

        var lesson = await GetOrCreateLessonAsync(courseId, lessonSlug, lessonTitle,
            $"Ngu phap JLPT {level}", 99, ct);

        var existingGrammarIds = await _db.GrammarPoints.AsNoTracking()
            .Where(g => g.LessonId == lesson.Id)
            .Select(g => g.Id)
            .ToHashSetAsync(ct);

        foreach (var (entry, idx) in entries.Select((e, i) => (e, i)))
        {
            var id = StableGuid($"grammar_{entry.Id}");
            if (existingGrammarIds.Contains(id))
                continue;

            var grammarPoint = new GrammarPoint
            {
                Id = id,
                LessonId = lesson.Id,
                Title = entry.Pattern,
                Pattern = entry.Pattern,
                ExplanationVi = $"{entry.Meaning}\n\nCau truc: {entry.Formation}" +
                    (string.IsNullOrEmpty(entry.Notes) ? "" : $"\n\nGhi chu: {entry.Notes}"),
                SortOrder = idx
            };

            _db.GrammarPoints.Add(grammarPoint);

            if (entry.Examples is { Length: > 0 })
            {
                foreach (var (example, eIdx) in entry.Examples.Select((e, i) => (e, i)))
                {
                    _db.GrammarExamples.Add(new GrammarExample
                    {
                        Id = StableGuid($"gex_{entry.Id}_{eIdx}"),
                        GrammarPointId = id,
                        SentenceJa = example.Ja,
                        Reading = example.Furigana,
                        TranslationVi = example.En,
                        SortOrder = eIdx
                    });
                }
            }
        }

        await _db.SaveChangesAsync(ct);
        _logger.LogInformation("Imported {Total} grammar points for JLPT {Level}", entries.Length, level);
    }

    private async Task<Lesson> GetOrCreateLessonAsync(Guid courseId, string slug, string title,
        string? summary, int sortOrder, CancellationToken ct)
    {
        var lesson = await _db.Lessons.AsTracking()
            .SingleOrDefaultAsync(l => l.Slug == slug && l.CourseId == courseId, ct);

        if (lesson is not null)
            return lesson;

        lesson = new Lesson
        {
            Id = StableGuid(slug),
            CourseId = courseId,
            Slug = slug,
            Title = title,
            Summary = summary,
            Status = ContentStatus.Published,
            SortOrder = sortOrder,
            PublishedAt = DateTime.UtcNow
        };

        _db.Lessons.Add(lesson);
        await _db.SaveChangesAsync(ct);
        _logger.LogDebug("Created lesson: {Title} ({Slug})", title, slug);

        return lesson;
    }

    private async Task<KanjiLesson> GetOrCreateKanjiLessonAsync(Guid courseId, string slug, string title,
        string? description, int sortOrder, CancellationToken ct)
    {
        var lesson = await _db.KanjiLessons.AsTracking()
            .SingleOrDefaultAsync(l => l.Slug == slug && l.CourseId == courseId, ct);

        if (lesson is not null)
            return lesson;

        lesson = new KanjiLesson
        {
            Id = StableGuid($"k{slug}"),
            CourseId = courseId,
            Slug = slug,
            Title = title,
            Description = description,
            Status = ContentStatus.Published,
            SortOrder = sortOrder,
            PublishedAt = DateTime.UtcNow
        };

        _db.KanjiLessons.Add(lesson);
        await _db.SaveChangesAsync(ct);
        _logger.LogDebug("Created kanji lesson: {Title} ({Slug})", title, slug);

        return lesson;
    }

    private async Task EnsureVocabularyLinkAsync(Guid lessonId, Guid vocabularyId, CancellationToken ct)
    {
        var exists = await _db.LessonVocabulary.AnyAsync(lv => lv.LessonId == lessonId && lv.VocabularyId == vocabularyId, ct);
        if (!exists)
        {
            _db.LessonVocabulary.Add(new LessonVocabulary
            {
                LessonId = lessonId,
                VocabularyId = vocabularyId,
                SortOrder = 0
            });
            await _db.SaveChangesAsync(ct);
        }
    }

    private async Task<T?> LoadJsonAsync<T>(string relativePath, CancellationToken ct) where T : class
    {
        var path = Path.GetFullPath(Path.Combine(_dataRoot, relativePath));
        if (!File.Exists(path))
        {
            _logger.LogWarning("Data file not found: {Path}", path);
            return null;
        }

        await using var stream = File.OpenRead(path);
        var result = await JsonSerializer.DeserializeAsync<T>(stream, JsonOptions, ct);
        return result;
    }

    private static Guid StableGuid(string seed)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(seed));
        var guidBytes = new byte[16];
        Array.Copy(bytes, guidBytes, 16);
        return new Guid(guidBytes);
    }

    private static string SimplifyPos(string[] tags)
    {
        if (tags is null || tags.Length == 0)
            return "Unknown";

        foreach (var tag in tags)
        {
            if (PosMap.TryGetValue(tag, out var mapped))
                return mapped;
        }

        if (tags.Any(t => t.StartsWith('v'))) return "Verb";
        if (tags.Any(t => t.StartsWith("adj"))) return "Adj";
        if (tags.Any(t => t is "n" or "n-pref" or "n-suf")) return "Noun";

        return tags[0];
    }
}
