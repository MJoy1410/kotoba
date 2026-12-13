using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using Kotoba.Application.Ai;

namespace Kotoba.Infrastructure.Ai;

public sealed record YouTubeCaptionTrack(string BaseUrl, string LanguageCode, string? Kind);

// Reads a public YouTube watch page, pulls the caption track list out of the embedded player JSON and
// downloads the chosen track as timed-text JSON. No robots.txt check: captions are public data and the
// fetch goes through the same SSRF-guarded client as web imports.
public sealed class YouTubeKnowledgeFetcher(IHttpClientFactory factory) : IYouTubeKnowledgeFetcher
{
    private const int PageMaxBytes = 8_000_000;
    private const int CaptionMaxBytes = 8_000_000;
    private const int MaxChars = 200_000;

    private static readonly Regex VideoIdPattern = new(
        @"(?:[?&]v=|youtu\.be/|/(?:shorts|embed|live)/)([\w-]{11})", RegexOptions.Compiled);
    private static readonly Regex RawIdPattern = new(@"^[\w-]{11}$", RegexOptions.Compiled);
    private static readonly Regex OgTitlePattern = new(
        @"<meta[^>]+(?:property|name)\s*=\s*[""']og:title[""'][^>]+content\s*=\s*[""']([^""']*)[""']",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex TitlePattern = new(@"<title[^>]*>(.*?)</title>",
        RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.Compiled);

    public static string? ParseVideoId(string url)
    {
        if (string.IsNullOrWhiteSpace(url)) return null;
        var trimmed = url.Trim();
        if (RawIdPattern.IsMatch(trimmed)) return trimmed;
        var match = VideoIdPattern.Match(trimmed);
        return match.Success ? match.Groups[1].Value : null;
    }

    public async Task<FetchedKnowledge> FetchAsync(string url, CancellationToken ct)
    {
        var videoId = ParseVideoId(url) ?? throw new AiKnowledgeImportException("import.unsupported");
        var pageUri = new Uri($"https://www.youtube.com/watch?v={videoId}");
        var html = await AiIngestionHttp.GetStringAsync(factory, pageUri, PageMaxBytes, ct);

        var tracks = ExtractCaptionTracks(html);
        var track = PickTrack(tracks) ?? throw new AiKnowledgeImportException("import.no_captions");
        var captionUrl = track.BaseUrl + (track.BaseUrl.Contains('?') ? "&fmt=json3" : "?fmt=json3");
        var json = await AiIngestionHttp.GetStringAsync(factory, new Uri(captionUrl), CaptionMaxBytes, ct);
        var text = ParseCaptionJson(json);
        if (string.IsNullOrWhiteSpace(text)) throw new AiKnowledgeImportException("import.no_captions");
        if (text.Length > MaxChars) text = text[..MaxChars];

        return new FetchedKnowledge(TitleOf(html, videoId), text, url);
    }

    private static YouTubeCaptionTrack? PickTrack(IReadOnlyList<YouTubeCaptionTrack> tracks)
    {
        bool IsAsr(YouTubeCaptionTrack t) => string.Equals(t.Kind, "asr", StringComparison.OrdinalIgnoreCase);
        YouTubeCaptionTrack? First(bool negated, Func<YouTubeCaptionTrack, bool> pred)
            => tracks.FirstOrDefault(t => pred(t) && IsAsr(t) == negated);

        return First(false, t => t.LanguageCode == "ja")
            ?? First(true, t => t.LanguageCode == "ja")
            ?? tracks.FirstOrDefault(t => t.LanguageCode.StartsWith("ja", StringComparison.OrdinalIgnoreCase))
            ?? First(false, t => t.LanguageCode == "en")
            ?? First(true, t => t.LanguageCode == "en")
            ?? tracks.FirstOrDefault();
    }

    private static string TitleOf(string html, string videoId)
    {
        var og = OgTitlePattern.Match(html);
        if (og.Success && WebUtility.HtmlDecode(og.Groups[1].Value).Trim() is { Length: > 0 } decoded)
            return decoded;
        var title = TitlePattern.Match(html);
        if (title.Success)
        {
            var text = WebUtility.HtmlDecode(title.Groups[1].Value).Trim();
            if (text.EndsWith(" - YouTube", StringComparison.OrdinalIgnoreCase))
                text = text[..^" - YouTube".Length].Trim();
            if (text.Length > 0) return text;
        }

        return $"YouTube {videoId}";
    }

    // Locates the "captionTracks" array inside the page JSON and bracket-scans it (respecting strings,
    // so brackets inside URLs or quotes do not end the scan early), then parses it with JsonDocument.
    public static IReadOnlyList<YouTubeCaptionTrack> ExtractCaptionTracks(string html)
    {
        if (string.IsNullOrWhiteSpace(html)) return [];
        var marker = html.IndexOf("\"captionTracks\":", StringComparison.Ordinal);
        if (marker < 0) return [];
        var start = html.IndexOf('[', marker);
        if (start < 0) return [];

        var depth = 0;
        var inString = false;
        var escaped = false;
        for (var i = start; i < html.Length; i++)
        {
            var c = html[i];
            if (inString)
            {
                if (escaped) escaped = false;
                else if (c == '\\') escaped = true;
                else if (c == '"') inString = false;
                continue;
            }

            if (c == '"') inString = true;
            else if (c is '[' or '{') depth++;
            else if (c is ']' or '}')
            {
                if (--depth == 0) return ParseTracks(html[start..(i + 1)]);
            }
        }

        return [];
    }

    private static IReadOnlyList<YouTubeCaptionTrack> ParseTracks(string arrayJson)
    {
        try
        {
            using var doc = JsonDocument.Parse(arrayJson);
            if (doc.RootElement.ValueKind != JsonValueKind.Array) return [];
            var tracks = new List<YouTubeCaptionTrack>();
            foreach (var item in doc.RootElement.EnumerateArray())
            {
                var baseUrl = Get(item, "baseUrl");
                if (string.IsNullOrWhiteSpace(baseUrl)) continue;
                tracks.Add(new YouTubeCaptionTrack(baseUrl, Get(item, "languageCode") ?? "", Get(item, "kind")));
            }

            return tracks;
        }
        catch (JsonException)
        {
            return [];
        }
    }

    // Parses a json3 caption payload: event segments concatenated per event, events joined by newlines.
    // Rolling auto-captions repeat the previous line, so consecutive duplicates collapse to one.
    public static string ParseCaptionJson(string json)
    {
        if (string.IsNullOrWhiteSpace(json)) return "";
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (!doc.RootElement.TryGetProperty("events", out var events) || events.ValueKind != JsonValueKind.Array)
                return "";

            var lines = new List<string>();
            foreach (var ev in events.EnumerateArray())
            {
                if (!ev.TryGetProperty("segs", out var segs) || segs.ValueKind != JsonValueKind.Array) continue;
                var text = "";
                foreach (var seg in segs.EnumerateArray())
                    text += Get(seg, "utf8") ?? "";
                text = WebUtility.HtmlDecode(text).Trim();
                if (text.Length == 0) continue;
                if (lines.Count > 0 && lines[^1] == text) continue;
                lines.Add(text);
            }

            return string.Join("\n", lines);
        }
        catch (JsonException)
        {
            return "";
        }
    }

    private static string? Get(JsonElement element, string property)
        => element.ValueKind == JsonValueKind.Object
           && element.TryGetProperty(property, out var value)
           && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
}
