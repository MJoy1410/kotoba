using System.Data;
using Kotoba.Application.Authorization;
using Kotoba.Application.Curriculum;
using Kotoba.Domain.Curriculum;
using Kotoba.Infrastructure.Authentication;
using Kotoba.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Kotoba.Infrastructure.Curriculum;

public sealed partial class CurriculumStore(KotobaDbContext db, Kotoba.Application.Media.IMediaFiles mediaFiles) : Kotoba.Application.Learning.IPersonalLearningStore, ICurriculumStore, ILessonContentStore, Kotoba.Application.Kanji.IKanjiStore, Kotoba.Application.Media.IMediaStore
{
    public async Task<CurriculumResult> CourseAsync(Guid id, CancellationToken ct)
    {
        var row = await db.Courses.AsNoTracking().SingleOrDefaultAsync(c => c.Id == id, ct);
        return row is null ? Error("not_found") : new(View(row));
    }
    public async Task<CurriculumResult> CoursesAsync(CurriculumQuery query, bool editorial, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        var source = db.Courses.AsNoTracking();
        if (query.Kind is not null) { var kind = Enum.Parse<CourseKind>(query.Kind); source = source.Where(c => c.Kind == kind); }
        if (!editorial) source = source.Where(c => c.Status == ContentStatus.Published && c.ArchivedAt == null);
        if (query.Query.Length > 0)
        {
            var text = query.Query.ToLowerInvariant();
            source = source.Where(c => c.Title.ToLower().Contains(text) || c.Slug.Contains(text));
        }
        var total = await source.CountAsync(ct);
        var rows = await source.OrderBy(c => c.SortOrder).ThenBy(c => c.Id).Skip((query.Page - 1) * query.PageSize).Take(query.PageSize).ToArrayAsync(ct);
        await tx.CommitAsync(ct);
        return new(new CurriculumPage<CourseView>(rows.Select(View).ToArray(), query.Page, query.PageSize, total));
    }

    public async Task<CurriculumResult> LessonsAsync(Guid courseId, CurriculumQuery query, bool editorial, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        if (!await db.Courses.AnyAsync(c => c.Id == courseId && c.Kind == CourseKind.Japanese && (editorial || c.Status == ContentStatus.Published && c.ArchivedAt == null), ct))
            return Error("not_found");
        var source = db.Lessons.AsNoTracking().Where(l => l.CourseId == courseId);
        if (!editorial) source = source.Where(l => l.Status == ContentStatus.Published && l.ArchivedAt == null);
        if (query.Query.Length > 0)
        {
            var text = query.Query.ToLowerInvariant();
            source = source.Where(l => l.Title.ToLower().Contains(text) || l.Slug.Contains(text));
        }
        var total = await source.CountAsync(ct);
        var rows = await source.OrderBy(l => l.SortOrder).ThenBy(l => l.Id).Skip((query.Page - 1) * query.PageSize).Take(query.PageSize).ToArrayAsync(ct);
        await tx.CommitAsync(ct);
        return new(new CurriculumPage<LessonView>(rows.Select(View).ToArray(), query.Page, query.PageSize, total));
    }

    public async Task<CurriculumResult> LessonAsync(Guid id, CancellationToken ct)
    {
        var row = await (from lesson in db.Lessons.AsNoTracking()
                         join course in db.Courses on lesson.CourseId equals course.Id
                         where lesson.Id == id && lesson.Status == ContentStatus.Published && lesson.ArchivedAt == null
                             && course.Status == ContentStatus.Published && course.ArchivedAt == null
                         select lesson).SingleOrDefaultAsync(ct);
        return row is null ? Error("not_found") : new(View(row));
    }

    public async Task<CurriculumResult> SaveCourseAsync(CurriculumActor actor, Guid? id, CourseInput input, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var gate = await AuthorizeAsync(actor, Permissions.ContentDraftWrite, true, ct);
        if (gate.Error is not null) return gate;
        var course = id.HasValue ? await db.Courses.SingleOrDefaultAsync(c => c.Id == id, ct) : new Course { CreatedBy = actor.Id };
        if (course is null) return Error("not_found");
        if (id.HasValue && course.Version != input.Version) return Error("changed");
        if (course.ArchivedAt is not null) return Error("archived");
        if (id.HasValue && input.Kind is not null && input.Kind != course.Kind.ToString()) return Error("course_kind_locked");
        if (!id.HasValue) course.Kind = input.Kind == "Kanji" ? CourseKind.Kanji : CourseKind.Japanese;
        course.Slug = input.Slug!;
        course.Title = input.Title!;
        course.Description = input.Description;
        course.JlptLevel = input.JlptLevel!;
        if (id.HasValue && await (from l in db.Lessons join link in db.LessonVocabulary on l.Id equals link.LessonId join v in db.VocabularyEntries on link.VocabularyId equals v.Id
                                 where l.CourseId == course.Id && v.JlptLevel != input.JlptLevel select v.Id).AnyAsync(ct)) return Error("level_mismatch");
        if (id.HasValue && await (from l in db.KanjiLessons join i in db.KanjiLessonItems on l.Id equals i.KanjiLessonId join k in db.KanjiCharacters on i.KanjiId equals k.Id
                                 where l.CourseId == course.Id && k.JlptLevel != input.JlptLevel select k.Id).AnyAsync(ct)) return Error("level_mismatch");
        course.SortOrder = input.SortOrder!.Value;
        course.UpdatedAt = DateTime.UtcNow;
        course.Version = Guid.NewGuid();
        if (!id.HasValue) db.Courses.Add(course);
        return await PersistAsync(View(course), ct);
    }

    public async Task<CurriculumResult> SaveLessonAsync(CurriculumActor actor, Guid? id, Guid? courseId, LessonInput input, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var gate = await AuthorizeAsync(actor, Permissions.ContentDraftWrite, false, ct);
        if (gate.Error is not null) return gate;
        var lesson = id.HasValue ? await db.Lessons.SingleOrDefaultAsync(l => l.Id == id, ct) : new Lesson { CourseId = courseId!.Value };
        if (lesson is null) return Error("not_found");
        if (id.HasValue && lesson.Version != input.Version) return Error("changed");
        if (lesson.ArchivedAt is not null) return Error("archived");
        if (lesson.Status == ContentStatus.Published && gate.Value is not true) return Error("forbidden");
        var course = await db.Courses.SingleOrDefaultAsync(c => c.Id == lesson.CourseId, ct);
        if (course is null) return Error("not_found");
        if (course.Kind != CourseKind.Japanese) return Error("course_kind_mismatch");
        if (course.ArchivedAt is not null) return Error("course_unavailable");
        lesson.Slug = input.Slug!;
        lesson.Title = input.Title!;
        lesson.Summary = input.Summary;
        lesson.SortOrder = input.SortOrder!.Value;
        lesson.UpdatedAt = DateTime.UtcNow;
        lesson.Version = Guid.NewGuid();
        if (!id.HasValue) db.Lessons.Add(lesson);
        return await PersistAsync(View(lesson), ct);
    }

    public async Task<CurriculumResult> TransitionAsync(CurriculumActor actor, bool course, Guid id, string action, Guid version, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var permission = action switch { "publish" => Permissions.ContentPublish, "unpublish" => Permissions.ContentUnpublish, _ => Permissions.ContentArchive };
        var gate = await AuthorizeAsync(actor, permission, course || action != "publish", ct);
        if (gate.Error is not null) return gate;
        var now = DateTime.UtcNow;
        if (course)
        {
            var row = await db.Courses.SingleOrDefaultAsync(c => c.Id == id, ct);
            if (row is null) return Error("not_found");
            if (row.Version != version) return Error("changed");
            if (row.ArchivedAt is not null) return action == "archive" ? new(View(row)) : Error("archived");
            if (action == "publish" && row.Status == ContentStatus.Published || action == "unpublish" && row.Status == ContentStatus.Draft) return new(View(row));
            if (action == "archive") row.ArchivedAt = now;
            else { row.Status = action == "publish" ? ContentStatus.Published : ContentStatus.Draft; row.PublishedAt = action == "publish" ? now : null; }
            row.UpdatedAt = now;
            row.Version = Guid.NewGuid();
            return await PersistAsync(View(row), ct);
        }
        var lesson = await db.Lessons.SingleOrDefaultAsync(l => l.Id == id, ct);
        if (lesson is null) return Error("not_found");
        if (lesson.Version != version) return Error("changed");
        if (lesson.ArchivedAt is not null) return action == "archive" ? new(View(lesson)) : Error("archived");
        if (action == "publish" && !await db.Courses.AnyAsync(c => c.Id == lesson.CourseId && c.Status == ContentStatus.Published && c.ArchivedAt == null, ct))
            return Error("course_unavailable");
        if (action == "publish") { var valid = await ValidatePublicationAsync(lesson.Id, ct); if (valid.Error is not null) return valid; }
        if (action == "publish" && lesson.Status == ContentStatus.Published || action == "unpublish" && lesson.Status == ContentStatus.Draft) return new(View(lesson));
        if (action == "archive") lesson.ArchivedAt = now;
        else { lesson.Status = action == "publish" ? ContentStatus.Published : ContentStatus.Draft; lesson.PublishedAt = action == "publish" ? now : null; }
        lesson.UpdatedAt = now;
        lesson.Version = Guid.NewGuid();
        return await PersistAsync(View(lesson), ct);
    }

    private async Task<CurriculumResult> AuthorizeAsync(CurriculumActor actor, string permission, bool adminOnly, CancellationToken ct)
    {
        // Serialize parent/child state changes; user lock also coordinates with role/session revocation.
        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(126349009, 10)", ct);
        var user = await db.Users.FromSqlInterpolated($"SELECT * FROM users WHERE id = {actor.Id} FOR UPDATE").SingleOrDefaultAsync(ct);
        if (!AuthenticationSessions.CanAuthenticate(user) || user!.SecurityStamp != actor.Stamp
            || !await db.RefreshTokens.AnyAsync(t => t.UserId == actor.Id && t.FamilyId == actor.FamilyId && t.UsedAt == null && t.RevokedAt == null && t.ExpiresAt > DateTime.UtcNow, ct))
            return new(Error: "auth.invalid_session");
        var roles = await (from membership in db.UserRoles join role in db.Roles on membership.RoleId equals role.Id
                           where membership.UserId == actor.Id select role.Name).ToArrayAsync(ct);
        var admin = roles.Contains(RoleNames.Admin);
        var permitted = await (from membership in db.UserRoles join claim in db.RoleClaims on membership.RoleId equals claim.RoleId
                               where membership.UserId == actor.Id && claim.ClaimType == Permissions.ClaimType && claim.ClaimValue == permission
                               select claim.Id).AnyAsync(ct);
        return !permitted || adminOnly && !admin ? Error("forbidden") : new(admin);
    }

    private async Task<CurriculumResult> PersistAsync(object view, CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
            await db.Database.CurrentTransaction!.CommitAsync(ct);
            return new(view);
        }
        catch (DbUpdateConcurrencyException) { return Error("changed"); }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "ux_courses_slug" or "ux_lessons_course_slug" })
        { return Error("slug_in_use"); }
    }
    private static CurriculumResult Error(string code) => new(Error: $"curriculum.{code}");
    private static CourseView View(Course c) => new(c.Id, c.Slug, c.Title, c.Description, c.JlptLevel, c.Status.ToString(), c.SortOrder, c.PublishedAt, c.ArchivedAt, c.CreatedAt, c.UpdatedAt, c.Version, c.Kind.ToString());
    private static LessonView View(Lesson l) => new(l.Id, l.CourseId, l.Slug, l.Title, l.Summary, l.Status.ToString(), l.SortOrder, l.PublishedAt, l.ArchivedAt, l.CreatedAt, l.UpdatedAt, l.Version);
}
