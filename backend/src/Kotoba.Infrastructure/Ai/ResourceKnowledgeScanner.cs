using System.Text;
using System.Text.RegularExpressions;
using Kotoba.Application.Ai;
using Microsoft.Extensions.Configuration;

namespace Kotoba.Infrastructure.Ai;

// Scans the local Markdown knowledge tree (resource/knowledge). Each file becomes one import item; the
// level comes from a JLPT-Nx folder marker and the kind from the folder family.
public sealed class ResourceKnowledgeScanner(IConfiguration config) : IResourceKnowledgeScanner
{
    private const int MaxChars = 200_000;

    private static readonly Regex LevelPattern = new(@"JLPT-(N[1-5])", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public async Task<IReadOnlyList<ResourceKnowledgeFile>> ScanAsync(CancellationToken ct)
    {
        var root = FindRoot();
        if (root is null || !Directory.Exists(root)) return [];

        var files = Directory.EnumerateFiles(root, "*.md", SearchOption.AllDirectories)
            .Where(f => !string.Equals(Path.GetFileName(f), "README.md", StringComparison.OrdinalIgnoreCase))
            .OrderBy(f => Relative(root, f), StringComparer.Ordinal);

        var result = new List<ResourceKnowledgeFile>();
        foreach (var path in files)
        {
            ct.ThrowIfCancellationRequested();
            var relative = Relative(root, path);
            var body = await File.ReadAllTextAsync(path, Encoding.UTF8, ct);
            if (body.Length > MaxChars) body = body[..MaxChars];
            var level = LevelPattern.Match(relative) is { Success: true } m ? m.Groups[1].Value.ToUpperInvariant() : null;
            result.Add(new ResourceKnowledgeFile(relative, TitleOf(body, path), body, level, KindOf(relative)));
        }

        return result;
    }

    private string? FindRoot()
    {
        var configured = config["Knowledge:ResourceRoot"];
        if (!string.IsNullOrWhiteSpace(configured)) return configured;

        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        for (var i = 0; i < 8 && dir is not null; i++, dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, "resource", "knowledge");
            if (Directory.Exists(candidate)) return candidate;
        }

        return Path.Combine(Directory.GetCurrentDirectory(), "resource", "knowledge");
    }

    private static string Relative(string root, string path)
        => Path.GetRelativePath(root, path).Replace('\\', '/');

    private static string TitleOf(string body, string path)
    {
        foreach (var line in body.Split('\n'))
        {
            var trimmed = line.Trim();
            if (trimmed.StartsWith("# ", StringComparison.Ordinal))
            {
                var title = trimmed[2..].Trim();
                if (title.Length > 0) return title;
            }
        }

        return Path.GetFileNameWithoutExtension(path);
    }

    private static string KindOf(string relative)
    {
        var lower = "/" + relative.ToLowerInvariant();
        if (lower.Contains("/transcripts/")) return "Listening";
        if (lower.Contains("/kanji/")) return "Kanji";
        return "Other";
    }
}
