using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Kotoba.Application.Curriculum;

namespace Kotoba.Application.Ai;

// Knowledge ingestion from local resources, web pages and YouTube. Every fetched item lands in the
// knowledge base as a Draft through IAiKnowledgeStore.SaveImportedAsync; content-hash dedupe makes
// re-imports safe. Fetchers (web / YouTube / scanner) are infrastructure-side ports.
public sealed record AiImportInput(string[]? Urls, string? Kind, string? JlptLevel, string? Transcript);
public sealed record AiImportItemResult(string Source, string Status, string? Message, Guid? DocumentId, string? Title, int ChunkCount);
public sealed record AiImportResult(AiImportItemResult[] Items, int Imported, int Duplicates, int Failed);
public sealed record FetchedKnowledge(string Title, string Body, string SourceUrl);
public sealed record ResourceKnowledgeFile(string RelativePath, string Title, string Body, string? JlptLevel, string Kind);

public interface IWebKnowledgeFetcher { Task<FetchedKnowledge> FetchAsync(string url, CancellationToken ct); }
public interface IYouTubeKnowledgeFetcher { Task<FetchedKnowledge> FetchAsync(string url, CancellationToken ct); }
public interface IResourceKnowledgeScanner { Task<IReadOnlyList<ResourceKnowledgeFile>> ScanAsync(CancellationToken ct); }

// Fetcher failures carry a stable import.* code so the caller can show it per item instead of failing the batch.
public sealed class AiKnowledgeImportException(string code) : Exception(code)
{
    public string Code { get; } = code;
}

public sealed class AiKnowledgeImportUseCases(
    IAiKnowledgeStore store,
    IWebKnowledgeFetcher web,
    IYouTubeKnowledgeFetcher youtube,
    IResourceKnowledgeScanner resource)
{
    private const int MinBodyChars = 200;
    private const int MaxBodyChars = 200_000;
    private const int MaxUrls = 20;

    private static readonly Regex LevelPattern = new(@"\bN([1-5])\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex VideoIdPattern = new(
        @"(?:[?&]v=|youtu\.be/|/(?:shorts|embed|live)/)([\w-]{11})",
        RegexOptions.Compiled);

    // The valid knowledge kinds mirror AiKnowledgeUseCases.Kind; kept local so this file stays standalone.
    private static bool ValidKind(string? kind) => kind is
        "Grammar" or "Vocabulary" or "Kanji" or "Listening" or "ExamStrategy" or "Other";

    public static string? DetectLevel(string text)
    {
        var match = LevelPattern.Match(text ?? "");
        return match.Success ? "N" + match.Groups[1].Value : null;
    }

    public async Task<CurriculumResult> ImportResourceAsync(CurriculumActor actor, string? jlptLevel, CancellationToken ct)
    {
        string? filter = null;
        if (!string.IsNullOrWhiteSpace(jlptLevel))
        {
            filter = AiText.Level(jlptLevel);
            if (filter is null) return AiText.Invalid("jlptLevel", "Choose a level from N5 to N1.");
        }

        var files = await resource.ScanAsync(ct);
        var items = new List<AiImportItemResult>();
        foreach (var file in files)
        {
            if (filter is not null && !string.Equals(AiText.Level(file.JlptLevel), filter, StringComparison.Ordinal))
                continue;
            var kind = ValidKind(file.Kind) ? file.Kind : null;
            if (kind is null)
            {
                items.Add(new AiImportItemResult(file.RelativePath, "failed", "import.unsupported", null, null, 0));
                continue;
            }

            var level = filter ?? AiText.Level(file.JlptLevel);
            items.Add(await ImportItemAsync(actor, "Resource", file.RelativePath,
                () => Task.FromResult(new FetchedKnowledge(file.Title, file.Body, file.RelativePath)),
                kind, level, null, ct));
        }

        return Aggregate(items);
    }

    public async Task<CurriculumResult> ImportWebAsync(CurriculumActor actor, AiImportInput input, CancellationToken ct)
    {
        var urls = UrlsOf(input);
        if (urls is null) return AiText.Invalid("urls", $"Provide between 1 and {MaxUrls} URLs.");
        var kind = input.Kind ?? "Other";
        if (!ValidKind(kind)) return AiText.Invalid("kind", "Choose Grammar, Vocabulary, Kanji, Listening, ExamStrategy or Other.");

        string? level = null;
        if (!string.IsNullOrWhiteSpace(input.JlptLevel))
        {
            level = AiText.Level(input.JlptLevel);
            if (level is null) return AiText.Invalid("jlptLevel", "Choose a level from N5 to N1.");
        }

        var items = new List<AiImportItemResult>();
        foreach (var url in urls)
            items.Add(await ImportItemAsync(actor, "Web", url, () => web.FetchAsync(url, ct),
                kind, level ?? DetectLevel(url), url, ct));
        return Aggregate(items);
    }

    public async Task<CurriculumResult> ImportYouTubeAsync(CurriculumActor actor, AiImportInput input, CancellationToken ct)
    {
        var urls = UrlsOf(input);
        if (urls is null) return AiText.Invalid("urls", $"Provide between 1 and {MaxUrls} URLs.");
        var kind = input.Kind ?? "Listening";
        if (!ValidKind(kind)) return AiText.Invalid("kind", "Choose Grammar, Vocabulary, Kanji, Listening, ExamStrategy or Other.");

        string? level = null;
        if (!string.IsNullOrWhiteSpace(input.JlptLevel))
        {
            level = AiText.Level(input.JlptLevel);
            if (level is null) return AiText.Invalid("jlptLevel", "Choose a level from N5 to N1.");
        }

        var transcript = AiText.Clean(input.Transcript);
        var items = new List<AiImportItemResult>();
        foreach (var url in urls)
        {
            // A pasted transcript skips the caption round-trip, but only makes sense for a single video.
            Func<Task<FetchedKnowledge>> fetch = transcript is not null && urls.Length == 1
                ? () => Task.FromResult(new FetchedKnowledge("YouTube: " + VideoIdOf(url), transcript!, url))
                : () => youtube.FetchAsync(url, ct);
            items.Add(await ImportItemAsync(actor, "YouTube", url, fetch, kind, level ?? DetectLevel(url), url, ct));
        }

        return Aggregate(items);
    }

    // Non-empty, trimmed, de-duplicated (order preserved) URL list, or null when the count is out of range.
    private static string[]? UrlsOf(AiImportInput input)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var urls = new List<string>();
        foreach (var raw in input.Urls ?? [])
        {
            var url = AiText.Clean(raw);
            if (url is not null && seen.Add(url)) urls.Add(url);
        }

        return urls.Count is >= 1 and <= MaxUrls ? urls.ToArray() : null;
    }

    private async Task<AiImportItemResult> ImportItemAsync(CurriculumActor actor, string origin, string sourceLabel,
        Func<Task<FetchedKnowledge>> fetch, string kind, string? level, string? sourceUrl, CancellationToken ct)
    {
        FetchedKnowledge fetched;
        try
        {
            fetched = await fetch();
        }
        catch (AiKnowledgeImportException ex)
        {
            return Failed(sourceLabel, ex.Code);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            return Failed(sourceLabel, "import.fetch_failed");
        }

        var body = (fetched.Body ?? "").Trim();
        if (body.Length < MinBodyChars) return Failed(sourceLabel, "import.too_short");
        if (body.Length > MaxBodyChars) body = body[..MaxBodyChars];

        var hash = ContentHash(body);
        if (await store.FindByContentHashAsync(hash, ct) is not null)
            return new AiImportItemResult(sourceLabel, "duplicate", null, null, null, 0);

        var title = Truncate(AiText.Clean(fetched.Title), 200) ?? Truncate(sourceLabel, 200) ?? "Untitled";
        var chunks = AiKnowledgeUseCases.Chunk(body);
        if (chunks.Count == 0) return Failed(sourceLabel, "import.too_short");

        // The level detected from the fetched title beats the URL-only guess but never overrides an explicit one.
        level ??= DetectLevel(title);
        var knowledge = new AiKnowledgeInput(title, Truncate(sourceLabel, 300), kind, level, null, body, null);
        var result = await store.SaveImportedAsync(actor, knowledge, origin, sourceUrl, hash, chunks, ct);
        if (result.Error == "ai.duplicate")
            return new AiImportItemResult(sourceLabel, "duplicate", null, null, title, 0);
        if (result.Error is not null) return Failed(sourceLabel, result.Error, title);

        var documentId = (result.Value as AiKnowledgeView)?.Id;
        return new AiImportItemResult(sourceLabel, "imported", null, documentId, title, chunks.Count);
    }

    private static AiImportItemResult Failed(string source, string message, string? title = null)
        => new(source, "failed", message, null, title, 0);

    private static CurriculumResult Aggregate(List<AiImportItemResult> items)
    {
        var result = new AiImportResult(items.ToArray(),
            items.Count(i => i.Status == "imported"),
            items.Count(i => i.Status == "duplicate"),
            items.Count(i => i.Status == "failed"));
        return new CurriculumResult(result);
    }

    private static string ContentHash(string body)
    {
        var normalized = body.Replace("\r\n", "\n");
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(normalized)));
    }

    private static string? Truncate(string? value, int max)
        => value is null ? null : value.Length <= max ? value : value[..max];

    // Last path segment of a YouTube URL, used as the title when a transcript is pasted in directly.
    private static string VideoIdOf(string url)
    {
        var match = VideoIdPattern.Match(url);
        if (match.Success) return match.Groups[1].Value;
        var segment = url.TrimEnd('/').Split('/', '?', '#').LastOrDefault(s => s.Length > 0);
        return Truncate(string.IsNullOrWhiteSpace(segment) ? url : segment, 60) ?? url;
    }
}
