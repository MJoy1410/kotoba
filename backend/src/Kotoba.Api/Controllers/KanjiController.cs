using Kotoba.Application.Authorization;
using Kotoba.Application.Kanji;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Kotoba.Api.Controllers;

[ApiController]
[Route("api")]
[Authorize(Policy = Permissions.LearningUse)]
public sealed class KanjiController(KanjiUseCases kanji) : CurriculumControllerBase
{
    [HttpGet("courses/{courseId:guid}/kanji-lessons")]
    public async Task<IActionResult> Lessons(Guid courseId, [FromQuery] int? page, [FromQuery] int? pageSize, [FromQuery] string? query, CancellationToken ct)
        => Respond(await kanji.LessonsAsync(courseId, Query(page, pageSize, query), false, ct));
    [HttpGet("kanji-lessons/{id:guid}")]
    public async Task<IActionResult> Lesson(Guid id, CancellationToken ct) => Respond(await kanji.LessonAsync(id, false, ct));
    [HttpGet("kanji/{id:guid}")]
    public async Task<IActionResult> Character(Guid id, CancellationToken ct) => Respond(await kanji.CharacterAsync(id, false, ct));
    [HttpGet("kanji/{id:guid}/vocabulary")]
    public async Task<IActionResult> Words(Guid id, [FromQuery] int? page, [FromQuery] int? pageSize, [FromQuery] string? query, CancellationToken ct)
        => Respond(await kanji.WordsAsync(id, Query(page, pageSize, query), false, ct));
    [HttpGet("vocabulary/{id:guid}/kanji")]
    public async Task<IActionResult> Word(Guid id, CancellationToken ct) => Respond(await kanji.VocabularyAsync(id, false, ct));
}
