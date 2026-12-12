using System.Text.Json.Serialization;

namespace Kotoba.Infrastructure.OpenJLPT;

public sealed record OpenJlptVocabEntry(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("word")] string Word,
    [property: JsonPropertyName("reading")] string Reading,
    [property: JsonPropertyName("romaji")] string Romaji,
    [property: JsonPropertyName("meanings")] string[] Meanings,
    [property: JsonPropertyName("level")] string Level,
    [property: JsonPropertyName("pos")] string[] Pos,
    [property: JsonPropertyName("jmdict_id")] int JmdictId,
    [property: JsonPropertyName("examples")] OpenJlptExample[] Examples,
    [property: JsonPropertyName("other_forms")] string[]? OtherForms = null
);

public sealed record OpenJlptExample(
    [property: JsonPropertyName("ja")] string Ja,
    [property: JsonPropertyName("furigana")] string? Furigana,
    [property: JsonPropertyName("en")] string En,
    [property: JsonPropertyName("tatoeba_id")] int? TatoebaId
);

public sealed record OpenJlptKanjiEntry(
    [property: JsonPropertyName("character")] string Character,
    [property: JsonPropertyName("level")] string Level,
    [property: JsonPropertyName("strokes")] int Strokes,
    [property: JsonPropertyName("grade")] int Grade,
    [property: JsonPropertyName("freq")] int Freq,
    [property: JsonPropertyName("radical")] string Radical,
    [property: JsonPropertyName("radical_number")] int RadicalNumber,
    [property: JsonPropertyName("onyomi")] string[] Onyomi,
    [property: JsonPropertyName("kunyomi")] string[] Kunyomi,
    [property: JsonPropertyName("meanings")] string[] Meanings,
    [property: JsonPropertyName("nanori")] string[]? Nanori = null,
    [property: JsonPropertyName("words")] string[]? Words = null,
    [property: JsonPropertyName("supplementary")] bool? Supplementary = null
);

public sealed record OpenJlptGrammarEntry(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("pattern")] string Pattern,
    [property: JsonPropertyName("romaji")] string Romaji,
    [property: JsonPropertyName("level")] string Level,
    [property: JsonPropertyName("meaning")] string Meaning,
    [property: JsonPropertyName("formation")] string Formation,
    [property: JsonPropertyName("examples")] OpenJlptGrammarExample[] Examples,
    [property: JsonPropertyName("tags")] string[] Tags,
    [property: JsonPropertyName("notes")] string? Notes,
    [property: JsonPropertyName("reading")] string? Reading = null
);

public sealed record OpenJlptGrammarExample(
    [property: JsonPropertyName("ja")] string Ja,
    [property: JsonPropertyName("furigana")] string Furigana,
    [property: JsonPropertyName("en")] string En
);
