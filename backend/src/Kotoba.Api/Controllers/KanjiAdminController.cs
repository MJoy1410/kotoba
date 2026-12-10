using Kotoba.Api.Filters;
using Kotoba.Application.Authorization;
using Kotoba.Application.Curriculum;
using Kotoba.Application.Kanji;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Kotoba.Api.Controllers;

[ApiController]
[Route("api/admin")]
[Authorize(Policy = Permissions.ContentDraftWrite)]
public sealed class KanjiAdminController(KanjiUseCases kanji) : CurriculumControllerBase
{
    [HttpGet("kanji")]
    public async Task<IActionResult> Library([FromQuery] int? page, [FromQuery] int? pageSize, [FromQuery] string? query, CancellationToken ct)
        => Respond(await kanji.ListAsync(Query(page, pageSize, query), ct));
    [HttpGet("kanji/{id:guid}")]
    public async Task<IActionResult> Character(Guid id, CancellationToken ct) => Respond(await kanji.CharacterAsync(id, true, ct));
    [HttpPost("kanji")]
    [ServiceFilter(typeof(SessionRequestFilter))]
    public async Task<IActionResult> Create(KanjiInput input, CancellationToken ct)
    {
        var r = await kanji.SaveAsync(Actor(), null, input, ct);
        return r.Error is null ? Created($"/api/admin/kanji/{((KanjiView)r.Value!).Id}", r.Value) : Respond(r);
    }
    [HttpPut("kanji/{id:guid}")]
    [ServiceFilter(typeof(SessionRequestFilter))]
    public async Task<IActionResult> Update(Guid id, KanjiInput input, CancellationToken ct) => Respond(await kanji.SaveAsync(Actor(), id, input, ct));
    [HttpPost("kanji/{id:guid}/archive")]
    [ServiceFilter(typeof(SessionRequestFilter))]
    public async Task<IActionResult> Archive(Guid id, VersionInput input, CancellationToken ct) => Respond(await kanji.ArchiveAsync(Actor(), id, input, ct));
    [HttpGet("courses/{courseId:guid}/kanji-lessons")]
    public async Task<IActionResult> Lessons(Guid courseId, [FromQuery] int? page, [FromQuery] int? pageSize, [FromQuery] string? query, CancellationToken ct)
        => Respond(await kanji.LessonsAsync(courseId, Query(page, pageSize, query), true, ct));
    [HttpGet("kanji-lessons/{id:guid}")]
    public async Task<IActionResult> Lesson(Guid id, CancellationToken ct) => Respond(await kanji.LessonAsync(id, true, ct));
    [HttpPost("courses/{courseId:guid}/kanji-lessons")]
    [ServiceFilter(typeof(SessionRequestFilter))]
    public async Task<IActionResult> CreateLesson(Guid courseId, KanjiLessonInput input, CancellationToken ct)
    {
        var r = await kanji.SaveLessonAsync(Actor(), null, courseId, input, ct);
        return r.Error is null ? Created($"/api/admin/kanji-lessons/{((KanjiLessonView)r.Value!).Id}", r.Value) : Respond(r);
    }
    [HttpPut("kanji-lessons/{id:guid}")]
    [ServiceFilter(typeof(SessionRequestFilter))]
    public async Task<IActionResult> UpdateLesson(Guid id, KanjiLessonInput input, CancellationToken ct) => Respond(await kanji.SaveLessonAsync(Actor(), id, null, input, ct));
    [HttpPut("kanji-lessons/{id:guid}/items")]
    [ServiceFilter(typeof(SessionRequestFilter))]
    public async Task<IActionResult> Items(Guid id, KanjiItemsInput input, CancellationToken ct) => Respond(await kanji.ItemsAsync(Actor(), id, input, ct));
    [HttpPut("kanji-lessons/{id:guid}/content")]
    [ServiceFilter(typeof(SessionRequestFilter))]
    public async Task<IActionResult> Content(Guid id, KanjiContentInput input, CancellationToken ct) => Respond(await kanji.ContentAsync(Actor(), id, input, ct));
    [HttpPost("kanji-lessons/{id:guid}/{operation:regex(^(publish|unpublish|archive)$)}")]
    [ServiceFilter(typeof(SessionRequestFilter))]
    public async Task<IActionResult> Transition(Guid id, string operation, VersionInput input, CancellationToken ct) => Respond(await kanji.TransitionAsync(Actor(), id, operation, input, ct));
    [HttpGet("vocabulary/{id:guid}/kanji")]
    public async Task<IActionResult> Word(Guid id, CancellationToken ct) => Respond(await kanji.VocabularyAsync(id, true, ct));
    [HttpPut("vocabulary/{id:guid}/kanji")]
    [ServiceFilter(typeof(SessionRequestFilter))]
    public async Task<IActionResult> Links(Guid id, VocabularyKanjiInput input, CancellationToken ct) => Respond(await kanji.LinkAsync(Actor(), id, input, ct));
    [HttpGet("kanji/{id:guid}/vocabulary")]
    public async Task<IActionResult> Words(Guid id, [FromQuery] int? page, [FromQuery] int? pageSize, [FromQuery] string? query, CancellationToken ct)
        => Respond(await kanji.WordsAsync(id, Query(page, pageSize, query), true, ct));
}
