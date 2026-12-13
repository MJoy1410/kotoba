namespace Kotoba.Domain.Curriculum;

/// <summary>JLPT levels supported by the curriculum, ordered from easiest to hardest.</summary>
public static class JlptLevels
{
    public static readonly IReadOnlyList<string> All = ["N5", "N4", "N3", "N2", "N1"];

    public static bool IsSupported(string? level) => level is "N5" or "N4" or "N3" or "N2" or "N1";
}
