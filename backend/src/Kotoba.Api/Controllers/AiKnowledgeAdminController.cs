using Kotoba.Api.Filters;
using Kotoba.Application.Ai;
using Kotoba.Application.Authorization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Kotoba.Api.Controllers;

public sealed record AiTransitionRequest(string? Action, Guid? Version);
public sealed record AiEmbedRequest(Guid? KeyId);

[ApiController]
[Route("api/admin/ai/knowledge")]
[Authorize]
[Authorize(Policy = Permissions.AiKnowledgeWrite)]
public sealed class AiKnowledgeAdminController(AiKnowledgeUseCases knowledge) : AiControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] int? page, [FromQuery] int? pageSize, [FromQuery] string? query, CancellationToken ct)
        => AiRespond(await knowledge.ListAsync(Query(page, pageSize, query), ct));

    [HttpPost]
    [ServiceFilter(typeof(SessionRequestFilter))]
    public async Task<IActionResult> Create(AiKnowledgeInput input, CancellationToken ct) => AiRespond(await knowledge.SaveAsync(Actor(), null, input, ct));

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Read(Guid id, CancellationToken ct) => AiRespond(await knowledge.ReadAsync(id, ct));

    [HttpPut("{id:guid}")]
    [ServiceFilter(typeof(SessionRequestFilter))]
    public async Task<IActionResult> Update(Guid id, AiKnowledgeInput input, CancellationToken ct) => AiRespond(await knowledge.SaveAsync(Actor(), id, input, ct));

    [HttpPost("{id:guid}/transition")]
    [ServiceFilter(typeof(SessionRequestFilter))]
    public async Task<IActionResult> Transition(Guid id, AiTransitionRequest input, CancellationToken ct)
        => AiRespond(await knowledge.TransitionAsync(Actor(), id, input.Action ?? "", input.Version, ct));

    [HttpPost("{id:guid}/embed")]
    [ServiceFilter(typeof(SessionRequestFilter))]
    public async Task<IActionResult> Embed(Guid id, AiEmbedRequest input, CancellationToken ct)
        => AiRespond(await knowledge.EmbedAsync(Actor(), id, input.KeyId, ct));
}
