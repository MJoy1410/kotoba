using Kotoba.Api.Filters;
using Kotoba.Application.Ai;
using Kotoba.Application.Authorization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Kotoba.Api.Controllers;

[ApiController]
[Route("api/ai/sessions")]
[Authorize]
[Authorize(Policy = Permissions.AiUse)]
public sealed class AiConversationController(AiConversationUseCases conversations) : AiControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] int? page, [FromQuery] int? pageSize, CancellationToken ct)
        => AiRespond(await conversations.ListAsync(Actor(), Query(page, pageSize, null), ct));

    [HttpPost]
    [ServiceFilter(typeof(SessionRequestFilter))]
    public async Task<IActionResult> Start(AiSessionInput input, CancellationToken ct) => AiRespond(await conversations.StartAsync(Actor(), input, ct));

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Read(Guid id, CancellationToken ct) => AiRespond(await conversations.ReadAsync(Actor(), id, ct));

    [HttpPost("{id:guid}/turns")]
    [ServiceFilter(typeof(SessionRequestFilter))]
    public async Task<IActionResult> Turn(Guid id, AiTurnInput input, CancellationToken ct) => AiRespond(await conversations.TurnAsync(Actor(), id, input, ct));

    [HttpPost("{id:guid}/close")]
    [ServiceFilter(typeof(SessionRequestFilter))]
    public async Task<IActionResult> Close(Guid id, CancellationToken ct) => AiRespond(await conversations.CloseAsync(Actor(), id, ct));
}
