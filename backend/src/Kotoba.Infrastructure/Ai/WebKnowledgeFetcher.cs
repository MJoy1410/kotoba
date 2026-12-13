using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using Kotoba.Application.Ai;

namespace Kotoba.Infrastructure.Ai;

// Fetches one public web page (robots-respecting, SSRF-guarded) and reduces it to plain study text.
public sealed class WebKnowledgeFetcher(IHttpClientFactory factory) : IWebKnowledgeFetcher
{
    private const int MaxBytes = 2_000_000;
    private const int MaxChars = 200_000;

    public async Task<FetchedKnowledge> FetchAsync(string url, CancellationToken ct)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https"))
            throw new AiKnowledgeImportException("import.unsupported");
        if (!await AiIngestionHttp.IsAllowedByRobotsAsync(factory, uri, ct))
            throw new AiKnowledgeImportException("import.blocked");

        var html = await AiIngestionHttp.GetStringAsync(factory, uri, MaxBytes, ct);
        var (title, text) = AiHtmlText.Extract(html);
        if (text.Length > MaxChars) text = text[..MaxChars];
        return new FetchedKnowledge(title, text, url);
    }
}

// Pure HTML-to-text reduction: drops boilerplate blocks, keeps block structure as blank lines.
public static class AiHtmlText
{
    private const RegexOptions Opts = RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.Compiled;

    private static readonly Regex TitlePattern = new(@"<title[^>]*>(.*?)</title>", Opts);
    private static readonly Regex OgTitlePattern = new(
        @"<meta[^>]+(?:property|name)\s*=\s*[""']og:title[""'][^>]+content\s*=\s*[""']([^""']*)[""']", Opts);
    private static readonly Regex OgTitleReversedPattern = new(
        @"<meta[^>]+content\s*=\s*[""']([^""']*)[""'][^>]+(?:property|name)\s*=\s*[""']og:title[""']", Opts);
    private static readonly Regex BodyPattern = new(@"<body[^>]*>(.*?)</body>", Opts);
    private static readonly Regex RemovedBlocksPattern = new(
        @"<(script|style|noscript|svg|iframe|form|select|button|textarea|header|nav|footer|aside)\b[^>]*>.*?</\1\s*>", Opts);
    private static readonly Regex BlockPattern = new(
        @"</?(?:p|div|li|ul|ol|h[1-6]|tr|blockquote|section|article|br)\b[^>]*>", Opts);
    private static readonly Regex TagPattern = new(@"<[^>]*>", RegexOptions.Compiled);
    private static readonly Regex SpacesPattern = new(@"[ \t]+", RegexOptions.Compiled);
    private static readonly Regex BlankRunPattern = new(@"\n{3,}", RegexOptions.Compiled);

    public static (string Title, string Text) Extract(string html)
    {
        html ??= "";
        if (!html.Contains('<'))
            return ("", CleanText(html));

        var title = CleanInline(TitlePattern.Match(html) is { Success: true } m ? m.Groups[1].Value : "");
        if (title.Length == 0)
        {
            var og = OgTitlePattern.Match(html);
            if (!og.Success) og = OgTitleReversedPattern.Match(html);
            if (og.Success) title = CleanInline(og.Groups[1].Value);
        }

        var body = BodyPattern.Match(html) is { Success: true } b ? b.Groups[1].Value : html;
        body = RemovedBlocksPattern.Replace(body, "\n");
        body = BlockPattern.Replace(body, "\n");
        body = TagPattern.Replace(body, "");
        body = WebUtility.HtmlDecode(body);
        return (title, CleanText(body));
    }

    private static string CleanText(string text)
    {
        var builder = new StringBuilder();
        foreach (var line in text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n'))
        {
            var cleaned = SpacesPattern.Replace(line.Trim(), " ");
            if (cleaned.Length == 0) builder.Append('\n');
            else builder.Append(cleaned).Append('\n');
        }

        return BlankRunPattern.Replace(builder.ToString().Trim(), "\n\n").Trim();
    }

    private static string CleanInline(string text)
        => SpacesPattern.Replace(WebUtility.HtmlDecode(text).Trim(), " ").Trim();
}
