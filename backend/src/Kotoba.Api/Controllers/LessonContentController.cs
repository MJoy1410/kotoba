using Kotoba.Application.Authorization;
using Kotoba.Application.Curriculum;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Kotoba.Api.Controllers;

[ApiController]
[Authorize(Policy = Permissions.LearningUse)]
[Route("api")]
public sealed class LessonContentController(LessonContentUseCases content) : CurriculumControllerBase
{
    [HttpGet("lessons/{id:guid}/content")]
    public async Task<IActionResult> Lesson(Guid id, CancellationToken ct) => Respond(await content.ContentAsync(id, false, ct));

    [HttpGet("vocabulary/{id:guid}")]
    public async Task<IActionResult> Vocabulary(Guid id, CancellationToken ct) => Respond(await content.VocabularyAsync(id, false, ct));
}
