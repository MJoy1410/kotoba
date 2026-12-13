using System.Text;
using System.Text.RegularExpressions;

namespace Kotoba.Infrastructure.OpenJLPT;

/// <summary>A run of an example sentence; <see cref="Reading"/> is set only for runs that carry furigana.</summary>
public sealed record OpenJlptSegment(string Text, string? Reading);

/// <summary>A parsed example sentence: the kana reading of the whole sentence plus ruby segments.</summary>
public sealed record OpenJlptReading(string Reading, IReadOnlyList<OpenJlptSegment> Segments);

/// <summary>Pure text helpers that map OpenJLPT fields onto Kotoba curriculum fields.</summary>
public static partial class OpenJlptText
{
    public const int MaxSegments = 200;

    /// <summary>
    /// Parses OpenJLPT furigana markup such as <c>{信号|しんごう}が{青|あお}</c>.
    /// Segments are returned only when they reproduce <paramref name="sentence"/> exactly,
    /// because the curriculum rejects annotations that do not.
    /// </summary>
    public static OpenJlptReading ParseFurigana(string? furigana, string sentence)
    {
        if (string.IsNullOrWhiteSpace(furigana)) return new(sentence, []);

        var segments = new List<OpenJlptSegment>();
        var position = 0;
        foreach (Match match in Ruby().Matches(furigana))
        {
            if (match.Index > position) segments.Add(new(furigana[position..match.Index], null));
            var rubyText = match.Groups["text"].Value;
            var rubyReading = match.Groups["reading"].Value.Trim();
            segments.Add(new(rubyText, rubyReading.Length > 0 ? rubyReading : null));
            position = match.Index + match.Length;
        }
        if (position < furigana.Length) segments.Add(new(furigana[position..], null));

        var builder = new StringBuilder();
        foreach (var s in segments) builder.Append(s.Reading ?? s.Text);
        var fullReading = builder.ToString();
        if (string.IsNullOrWhiteSpace(fullReading)) fullReading = sentence;

        var valid = segments.Count is > 0 and <= MaxSegments
            && segments.All(s => s.Text.Length > 0)
            && string.Concat(segments.Select(s => s.Text)) == sentence;
        return new(fullReading, valid ? segments : []);
    }

    /// <summary>Maps JMdict part-of-speech tags onto the Vietnamese labels used by the vocabulary filters.</summary>
    public static string PartOfSpeech(IReadOnlyList<string?>? source)
    {
        var tags = (source ?? []).Where(t => !string.IsNullOrEmpty(t)).Select(t => t!).ToArray();
        foreach (var tag in tags)
        {
            if (PosLabels.TryGetValue(tag, out var label)) return label;
        }
        foreach (var tag in tags)
        {
            if (tag.StartsWith("v5", StringComparison.Ordinal)) return "Động từ nhóm 1";
            if (tag.StartsWith("v1", StringComparison.Ordinal)) return "Động từ nhóm 2";
            if (tag.StartsWith("vs", StringComparison.Ordinal) || tag is "vk" or "vz") return "Động từ nhóm 3";
            if (tag.StartsWith("adj", StringComparison.Ordinal)) return "Tính từ";
            if (tag.StartsWith("adv", StringComparison.Ordinal)) return "Trạng từ";
            if (tag == "n" || tag.StartsWith("n-", StringComparison.Ordinal)) return "Danh từ";
        }
        return "Khác";
    }

    /// <summary>Joins non-empty values and trims the result to <paramref name="max"/> characters.</summary>
    public static string Join(IEnumerable<string>? values, int max, string separator = "; ")
        => Clip(string.Join(separator, (values ?? []).Select(v => v?.Trim()).Where(v => !string.IsNullOrEmpty(v))), max);

    public static string Clip(string? value, int max)
    {
        var text = value?.Trim() ?? "";
        return text.Length <= max ? text : text[..max].TrimEnd();
    }

    /// <summary>Distinct, non-empty readings capped at the curriculum limit of 20 per kind.</summary>
    public static string[] Readings(IEnumerable<string>? values)
        => (values ?? []).Select(v => Clip(v, 100)).Where(v => v.Length > 0).Distinct(StringComparer.Ordinal).Take(20).ToArray();

    // Transitivity tags (vi, vt) are deliberately absent: they qualify a verb tag rather than name a part of speech.
    private static readonly IReadOnlyDictionary<string, string> PosLabels = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["n"] = "Danh từ", ["n-adv"] = "Danh từ", ["n-t"] = "Danh từ", ["n-pr"] = "Danh từ", ["n-pref"] = "Danh từ",
        ["pn"] = "Đại từ",
        ["v1"] = "Động từ nhóm 2", ["v1-s"] = "Động từ nhóm 2",
        ["vs"] = "Động từ nhóm 3", ["vs-i"] = "Động từ nhóm 3", ["vs-s"] = "Động từ nhóm 3", ["vk"] = "Động từ nhóm 3", ["vz"] = "Động từ nhóm 3",
        ["adj-i"] = "Tính từ đuôi い", ["adj-ix"] = "Tính từ đuôi い",
        ["adj-na"] = "Tính từ đuôi な",
        ["adv"] = "Trạng từ", ["adv-to"] = "Trạng từ",
        ["prt"] = "Trợ từ",
        ["suf"] = "Hậu tố", ["n-suf"] = "Hậu tố",
        ["pref"] = "Tiền tố",
        ["exp"] = "Biểu thức",
        ["int"] = "Thán từ",
        ["conj"] = "Liên từ",
        ["num"] = "Số từ",
        ["ctr"] = "Trợ số từ",
        ["aux"] = "Trợ động từ", ["aux-v"] = "Trợ động từ", ["aux-adj"] = "Trợ động từ",
        ["cop"] = "Hệ từ",
    };

    [GeneratedRegex(@"\{(?<text>[^{}|]+)\|(?<reading>[^{}]*)\}", RegexOptions.CultureInvariant)]
    private static partial Regex Ruby();
}
