using Kotoba.Api.Filters;
using Kotoba.Application.Authorization;
using Kotoba.Application.Curriculum;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Kotoba.Api.Controllers;

[ApiController]
[Route("api/admin")]
[Authorize(Policy = Permissions.ContentDraftWrite)]
public sealed class LessonContentAdminController(LessonContentUseCases content) : CurriculumControllerBase
{
    [HttpGet("vocabulary")]
    public async Task<IActionResult> Vocabulary([FromQuery] int? page, [FromQuery] int? pageSize, [FromQuery] string? query, CancellationToken ct)
        => Respond(await content.ListAsync(Query(page, pageSize, query), ct));

    [HttpGet("vocabulary/{id:guid}")]
    public async Task<IActionResult> Entry(Guid id, CancellationToken ct) => Respond(await content.VocabularyAsync(id, true, ct));

    [HttpGet("lessons/{id:guid}/content")]
    public async Task<IActionResult> Lesson(Guid id, CancellationToken ct) => Respond(await content.ContentAsync(id, true, ct));

    [HttpPost("vocabulary")]
    [ServiceFilter(typeof(SessionRequestFilter))]
    public async Task<IActionResult> CreateVocabulary(VocabularyInput input, CancellationToken ct)
    {
        var result = await content.SaveVocabularyAsync(Actor(), null, input, ct);
        return result.Error is null ? Created($"/api/admin/vocabulary/{((VocabularyView)result.Value!).Id}", result.Value) : Respond(result);
    }

    [HttpPut("vocabulary/{id:guid}")]
    [ServiceFilter(typeof(SessionRequestFilter))]
    public async Task<IActionResult> UpdateVocabulary(Guid id, VocabularyInput input, CancellationToken ct)
        => Respond(await content.SaveVocabularyAsync(Actor(), id, input, ct));

    [HttpPut("lessons/{id:guid}/vocabulary")]
    [ServiceFilter(typeof(SessionRequestFilter))]
    public async Task<IActionResult> Links(Guid id, VocabularyLinksInput input, CancellationToken ct)
        => Respond(await content.LinkAsync(Actor(), id, input, ct));

    [HttpPost("lessons/{id:guid}/grammar")]
    [ServiceFilter(typeof(SessionRequestFilter))]
    public async Task<IActionResult> CreateGrammar(Guid id, GrammarInput input, CancellationToken ct)
        => Respond(await content.GrammarAsync(Actor(), null, id, input, ct));

    [HttpPut("grammar/{id:guid}")]
    [ServiceFilter(typeof(SessionRequestFilter))]
    public async Task<IActionResult> UpdateGrammar(Guid id, GrammarInput input, CancellationToken ct)
        => Respond(await content.GrammarAsync(Actor(), id, null, input, ct));

    [HttpPost("grammar/{id:guid}/remove")]
    [ServiceFilter(typeof(SessionRequestFilter))]
    public async Task<IActionResult> RemoveGrammar(Guid id, VersionInput input, CancellationToken ct)
        => Respond(await content.RemoveGrammarAsync(Actor(), id, input, ct));
}
