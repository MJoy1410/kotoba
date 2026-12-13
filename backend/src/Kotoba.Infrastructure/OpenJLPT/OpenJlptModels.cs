using System.Text.Json.Serialization;

namespace Kotoba.Infrastructure.OpenJLPT;

// Shapes of the OpenJLPT JSON files (https://github.com/evanclan/OpenJLPT, CC BY-SA 4.0).
// Everything except identifiers is nullable: optional fields are absent or null in parts of the dataset
// (for example "freq" is null for some N1 kanji and "furigana" is missing on some examples).

public sealed record OpenJlptVocabEntry(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("word")] string Word,
    [property: JsonPropertyName("reading")] string? Reading,
    [property: JsonPropertyName("romaji")] string? Romaji,
    [property: JsonPropertyName("meanings")] string[]? Meanings,
    [property: JsonPropertyName("level")] string? Level,
    [property: JsonPropertyName("pos")] string[]? Pos,
    [property: JsonPropertyName("jmdict_id")] int? JmdictId,
    [property: JsonPropertyName("examples")] OpenJlptExample[]? Examples,
    [property: JsonPropertyName("other_forms")] string[]? OtherForms = null,
    [property: JsonPropertyName("other_readings")] string[]? OtherReadings = null);

public sealed record OpenJlptExample(
    [property: JsonPropertyName("ja")] string Ja,
    [property: JsonPropertyName("furigana")] string? Furigana,
    [property: JsonPropertyName("en")] string? En,
    [property: JsonPropertyName("tatoeba_id")] int? TatoebaId = null);

public sealed record OpenJlptKanjiEntry(
    [property: JsonPropertyName("character")] string Character,
    [property: JsonPropertyName("level")] string? Level,
    [property: JsonPropertyName("strokes")] int? Strokes,
    [property: JsonPropertyName("grade")] int? Grade,
    [property: JsonPropertyName("freq")] int? Freq,
    [property: JsonPropertyName("radical")] string? Radical,
    [property: JsonPropertyName("radical_number")] int? RadicalNumber,
    [property: JsonPropertyName("onyomi")] string[]? Onyomi,
    [property: JsonPropertyName("kunyomi")] string[]? Kunyomi,
    [property: JsonPropertyName("meanings")] string[]? Meanings,
    [property: JsonPropertyName("nanori")] string[]? Nanori = null,
    [property: JsonPropertyName("words")] string[]? Words = null,
    [property: JsonPropertyName("supplementary")] bool? Supplementary = null);

public sealed record OpenJlptGrammarEntry(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("pattern")] string Pattern,
    [property: JsonPropertyName("romaji")] string? Romaji,
    [property: JsonPropertyName("level")] string? Level,
    [property: JsonPropertyName("meaning")] string? Meaning,
    [property: JsonPropertyName("formation")] string? Formation,
    [property: JsonPropertyName("examples")] OpenJlptExample[]? Examples,
    [property: JsonPropertyName("tags")] string[]? Tags,
    [property: JsonPropertyName("notes")] string? Notes,
    [property: JsonPropertyName("reading")] string? Reading = null);
