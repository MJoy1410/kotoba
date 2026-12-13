using Kotoba.Api.Filters;
using Kotoba.Application.Ai;
using Kotoba.Application.Authorization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Kotoba.Api.Controllers;

[ApiController]
[Route("api/ai")]
[Authorize]
[Authorize(Policy = Permissions.AiUse)]
public sealed class AiController(AiKeyUseCases keys, AiTutorUseCases tutor) : AiControllerBase
{
    [HttpGet("status")]
    public async Task<IActionResult> Status(CancellationToken ct) => AiRespond(await keys.StatusAsync(Actor(), ct));

    [HttpGet("keys")]
    public async Task<IActionResult> Keys(CancellationToken ct) => AiRespond(await keys.ListAsync(Actor(), ct));

    [HttpPost("keys")]
    [ServiceFilter(typeof(SessionRequestFilter))]
    public async Task<IActionResult> SaveKey(AiKeyInput input, CancellationToken ct) => AiRespond(await keys.SaveAsync(Actor(), input, ct));

    [HttpDelete("keys/{id:guid}")]
    [ServiceFilter(typeof(SessionRequestFilter))]
    public async Task<IActionResult> RevokeKey(Guid id, CancellationToken ct) => AiRespond(await keys.RevokeAsync(Actor(), id, ct));

    [HttpPost("keys/{id:guid}/test")]
    [ServiceFilter(typeof(SessionRequestFilter))]
    public async Task<IActionResult> TestKey(Guid id, CancellationToken ct) => AiRespond(await keys.TestAsync(Actor(), id, ct));

    [HttpPost("correct")]
    [ServiceFilter(typeof(SessionRequestFilter))]
    public async Task<IActionResult> Correct(AiCorrectionInput input, CancellationToken ct) => AiRespond(await tutor.CorrectAsync(Actor(), input, ct));

    [HttpPost("lessons/{lessonId:guid}/qa")]
    [ServiceFilter(typeof(SessionRequestFilter))]
    public async Task<IActionResult> LessonQa(Guid lessonId, AiLessonQaInput input, CancellationToken ct)
        => AiRespond(await tutor.LessonQaAsync(Actor(), lessonId, input, ct));
}
