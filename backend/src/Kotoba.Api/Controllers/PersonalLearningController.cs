using Kotoba.Api.Filters;
using Kotoba.Application.Authorization;
using Kotoba.Application.Learning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Kotoba.Api.Controllers;

[ApiController]
[Route("api")]
[Authorize(Policy = Permissions.LearningUse)]
public sealed class PersonalLearningController(PersonalLearningUseCases learning) : CurriculumControllerBase
{
    [HttpGet("courses/{id:guid}/personal")]
    public async Task<IActionResult> Course(Guid id, CancellationToken ct) => Respond(await learning.CourseAsync(Actor(), id, ct));
    [HttpGet("lessons/{id:guid}/personal")]
    public async Task<IActionResult> Lesson(Guid id, CancellationToken ct) => Respond(await learning.ReadAsync(Actor(), id, false, ct));
    [HttpGet("kanji-lessons/{id:guid}/personal")]
    public async Task<IActionResult> Kanji(Guid id, CancellationToken ct) => Respond(await learning.ReadAsync(Actor(), id, true, ct));
    [HttpPut("lessons/{id:guid}/progress")]
    [ServiceFilter(typeof(SessionRequestFilter))]
    public async Task<IActionResult> Progress(Guid id, ProgressInput input, CancellationToken ct) => Respond(await learning.ProgressAsync(Actor(), id, false, input, ct));
    [HttpPut("kanji-lessons/{id:guid}/progress")]
    [ServiceFilter(typeof(SessionRequestFilter))]
    public async Task<IActionResult> KanjiProgress(Guid id, ProgressInput input, CancellationToken ct) => Respond(await learning.ProgressAsync(Actor(), id, true, input, ct));
    [HttpPut("kanji-lessons/{id:guid}/note")]
    [ServiceFilter(typeof(SessionRequestFilter))]
    [RequestSizeLimit(100000)]
    public async Task<IActionResult> KanjiNote(Guid id, NoteInput input, CancellationToken ct) => Respond(await learning.NoteAsync(Actor(), id, input, ct, true));
    [HttpPut("lessons/{id:guid}/note")]
    [ServiceFilter(typeof(SessionRequestFilter))]
    [RequestSizeLimit(100000)]
    public async Task<IActionResult> Note(Guid id, NoteInput input, CancellationToken ct) => Respond(await learning.NoteAsync(Actor(), id, input, ct));
}
