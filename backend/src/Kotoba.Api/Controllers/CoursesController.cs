using Kotoba.Application.Authorization;
using Kotoba.Application.Curriculum;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Kotoba.Api.Controllers;

[ApiController]
[Authorize(Policy = Permissions.LearningUse)]
[Route("api/courses")]
public sealed class CoursesController(CurriculumUseCases curriculum) : CurriculumControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] int? page, [FromQuery] int? pageSize, [FromQuery] string? query, [FromQuery] string? kind, CancellationToken ct)
        => Respond(await curriculum.CoursesAsync(Query(page, pageSize, query) with { Kind = kind }, false, ct));

    [HttpGet("{courseId:guid}/lessons")]
    public async Task<IActionResult> Lessons(Guid courseId, [FromQuery] int? page, [FromQuery] int? pageSize, [FromQuery] string? query, CancellationToken ct)
        => Respond(await curriculum.LessonsAsync(courseId, Query(page, pageSize, query), false, ct));

    [HttpGet("/api/lessons/{id:guid}")]
    public async Task<IActionResult> Lesson(Guid id, CancellationToken ct) => Respond(await curriculum.LessonAsync(id, ct));
}
