using System.Text.RegularExpressions;

namespace Kotoba.Application.Curriculum;

public sealed partial class CurriculumUseCases(ICurriculumStore store)
{
    public Task<CurriculumResult> CourseAsync(Guid id, CancellationToken ct) => store.CourseAsync(id, ct);
    public Task<CurriculumResult> CoursesAsync(CurriculumQuery query, bool editorial, CancellationToken ct)
        => ValidQuery(query) ? store.CoursesAsync(query with { Query = query.Query.Trim() }, editorial, ct) : Invalid("query", "Invalid pagination or search.");

    public Task<CurriculumResult> LessonsAsync(Guid courseId, CurriculumQuery query, bool editorial, CancellationToken ct)
        => ValidQuery(query) ? store.LessonsAsync(courseId, query with { Query = query.Query.Trim() }, editorial, ct) : Invalid("query", "Invalid pagination or search.");

    public Task<CurriculumResult> LessonAsync(Guid id, CancellationToken ct) => store.LessonAsync(id, ct);

    public Task<CurriculumResult> SaveCourseAsync(CurriculumActor actor, Guid? id, CourseInput input, CancellationToken ct)
    {
        input = input with { Slug = input.Slug?.Trim().ToLowerInvariant(), Title = input.Title?.Trim(), Description = Clean(input.Description), JlptLevel = input.JlptLevel?.Trim().ToUpperInvariant() };
        var errors = Validate(input.Slug, input.Title, input.SortOrder, input.Version, id.HasValue);
        if (input.Description?.Length > 4000) errors["description"] = ["Maximum 4000 characters."];
        if (!Kotoba.Domain.Curriculum.JlptLevels.IsSupported(input.JlptLevel)) errors["jlptLevel"] = ["Choose a JLPT level from N5 to N1."];
        if (input.Kind is not (null or "Japanese" or "Kanji")) errors["kind"] = ["Choose Japanese or Kanji."];
        return errors.Count > 0 ? Task.FromResult(new CurriculumResult(Error: "validation_failed", Errors: errors)) : store.SaveCourseAsync(actor, id, input, ct);
    }

    public Task<CurriculumResult> SaveLessonAsync(CurriculumActor actor, Guid? id, Guid? courseId, LessonInput input, CancellationToken ct)
    {
        input = input with { Slug = input.Slug?.Trim().ToLowerInvariant(), Title = input.Title?.Trim(), Summary = Clean(input.Summary) };
        var errors = Validate(input.Slug, input.Title, input.SortOrder, input.Version, id.HasValue);
        if (input.Summary?.Length > 2000) errors["summary"] = ["Maximum 2000 characters."];
        return errors.Count > 0 ? Task.FromResult(new CurriculumResult(Error: "validation_failed", Errors: errors)) : store.SaveLessonAsync(actor, id, courseId, input, ct);
    }

    public Task<CurriculumResult> TransitionAsync(CurriculumActor actor, bool course, Guid id, string action, VersionInput input, CancellationToken ct)
        => input.Version is null || input.Version == Guid.Empty ? Invalid("version", "Version is required.")
            : action is not ("publish" or "unpublish" or "archive") ? Task.FromResult(new CurriculumResult(Error: "curriculum.not_found"))
            : store.TransitionAsync(actor, course, id, action, input.Version.Value, ct);

    private static bool ValidQuery(CurriculumQuery q) => q.Page is >= 1 and <= 100000 && q.PageSize is >= 1 and <= 100 && q.Query.Length <= 100 && q.Kind is null or "Japanese" or "Kanji";
    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    private static Task<CurriculumResult> Invalid(string field, string message)
        => Task.FromResult(new CurriculumResult(Error: "validation_failed", Errors: new Dictionary<string, string[]> { [field] = [message] }));
    private static Dictionary<string, string[]> Validate(string? slug, string? title, int? order, Guid? version, bool update)
    {
        var errors = new Dictionary<string, string[]>();
        if (slug is not { Length: >= 1 and <= 100 } || !SlugPattern().IsMatch(slug)) errors["slug"] = ["Use lowercase letters, digits and single hyphens; maximum 100 characters."];
        if (title is not { Length: >= 1 and <= 200 }) errors["title"] = ["Title must contain 1–200 characters."];
        if (order is not (>= 0 and <= 1000000)) errors["sortOrder"] = ["Order must be between 0 and 1000000."];
        if (update && (version is null || version == Guid.Empty)) errors["version"] = ["Version is required."];
        return errors;
    }
    [GeneratedRegex("^[a-z0-9]+(?:-[a-z0-9]+)*$", RegexOptions.CultureInvariant)]
    private static partial Regex SlugPattern();
}
