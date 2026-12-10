using Kotoba.Api.Filters;
using Kotoba.Application.Authorization;
using Kotoba.Application.Curriculum;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Kotoba.Api.Controllers;

[ApiController]
[Route("api/admin")]
[Authorize(Policy = Permissions.ContentDraftWrite)]
public sealed class CurriculumAdminController(CurriculumUseCases curriculum) : CurriculumControllerBase
{
    [HttpGet("courses/{id:guid}")]
    public async Task<IActionResult> Course(Guid id, CancellationToken ct) => Respond(await curriculum.CourseAsync(id, ct));
    [HttpGet("courses")]
    public async Task<IActionResult> Courses([FromQuery] int? page, [FromQuery] int? pageSize, [FromQuery] string? query, [FromQuery] string? kind, CancellationToken ct)
        => Respond(await curriculum.CoursesAsync(Query(page, pageSize, query) with { Kind = kind }, true, ct));

    [HttpGet("courses/{courseId:guid}/lessons")]
    public async Task<IActionResult> Lessons(Guid courseId, [FromQuery] int? page, [FromQuery] int? pageSize, [FromQuery] string? query, CancellationToken ct)
        => Respond(await curriculum.LessonsAsync(courseId, Query(page, pageSize, query), true, ct));

    [HttpPost("courses")]
    [Authorize(Roles = RoleNames.Admin)]
    [ServiceFilter(typeof(SessionRequestFilter))]
    public async Task<IActionResult> CreateCourse(CourseInput input, CancellationToken ct)
        => Respond(await curriculum.SaveCourseAsync(Actor(), null, input, ct), true);

    [HttpPut("courses/{id:guid}")]
    [Authorize(Roles = RoleNames.Admin)]
    [ServiceFilter(typeof(SessionRequestFilter))]
    public async Task<IActionResult> UpdateCourse(Guid id, CourseInput input, CancellationToken ct)
        => Respond(await curriculum.SaveCourseAsync(Actor(), id, input, ct));

    [HttpPost("courses/{courseId:guid}/lessons")]
    [ServiceFilter(typeof(SessionRequestFilter))]
    public async Task<IActionResult> CreateLesson(Guid courseId, LessonInput input, CancellationToken ct)
        => Respond(await curriculum.SaveLessonAsync(Actor(), null, courseId, input, ct), true);

    [HttpPut("lessons/{id:guid}")]
    [ServiceFilter(typeof(SessionRequestFilter))]
    public async Task<IActionResult> UpdateLesson(Guid id, LessonInput input, CancellationToken ct)
        => Respond(await curriculum.SaveLessonAsync(Actor(), id, null, input, ct));

    [HttpPost("courses/{id:guid}/{operation:regex(^(publish|unpublish|archive)$)}")]
    [Authorize(Roles = RoleNames.Admin)]
    [ServiceFilter(typeof(SessionRequestFilter))]
    public async Task<IActionResult> CourseStatus(Guid id, string operation, VersionInput input, CancellationToken ct)
        => Respond(await curriculum.TransitionAsync(Actor(), true, id, operation, input, ct));

    [HttpPost("lessons/{id:guid}/{operation:regex(^(publish|unpublish|archive)$)}")]
    [ServiceFilter(typeof(SessionRequestFilter))]
    public async Task<IActionResult> LessonStatus(Guid id, string operation, VersionInput input, CancellationToken ct)
        => Respond(await curriculum.TransitionAsync(Actor(), false, id, operation, input, ct));
}
