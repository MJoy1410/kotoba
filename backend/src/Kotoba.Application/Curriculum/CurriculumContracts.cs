namespace Kotoba.Application.Curriculum;

public sealed record CourseInput(string? Slug, string? Title, string? Description, string? JlptLevel, int? SortOrder, Guid? Version, string? Kind = null);
public sealed record LessonInput(string? Slug, string? Title, string? Summary, int? SortOrder, Guid? Version);
public sealed record VersionInput(Guid? Version);
public sealed record CurriculumActor(Guid Id, string Stamp, Guid FamilyId);
public sealed record CurriculumQuery(int Page = 1, int PageSize = 20, string Query = "", string? Kind = null);
public sealed record CurriculumPage<T>(T[] Items, int Page, int PageSize, int Total);
public sealed record CourseView(Guid Id, string Slug, string Title, string? Description, string JlptLevel, string Status,
    int SortOrder, DateTime? PublishedAt, DateTime? ArchivedAt, DateTime CreatedAt, DateTime UpdatedAt, Guid Version, string Kind = "Japanese");
public sealed record LessonView(Guid Id, Guid CourseId, string Slug, string Title, string? Summary, string Status,
    int SortOrder, DateTime? PublishedAt, DateTime? ArchivedAt, DateTime CreatedAt, DateTime UpdatedAt, Guid Version);
public sealed record CurriculumResult(object? Value = null, string? Error = null, IReadOnlyDictionary<string, string[]>? Errors = null);

public interface ICurriculumStore
{
    Task<CurriculumResult> CourseAsync(Guid id, CancellationToken ct);
    Task<CurriculumResult> CoursesAsync(CurriculumQuery query, bool editorial, CancellationToken ct);
    Task<CurriculumResult> LessonsAsync(Guid courseId, CurriculumQuery query, bool editorial, CancellationToken ct);
    Task<CurriculumResult> LessonAsync(Guid id, CancellationToken ct);
    Task<CurriculumResult> SaveCourseAsync(CurriculumActor actor, Guid? id, CourseInput input, CancellationToken ct);
    Task<CurriculumResult> SaveLessonAsync(CurriculumActor actor, Guid? id, Guid? courseId, LessonInput input, CancellationToken ct);
    Task<CurriculumResult> TransitionAsync(CurriculumActor actor, bool course, Guid id, string action, Guid version, CancellationToken ct);
}
