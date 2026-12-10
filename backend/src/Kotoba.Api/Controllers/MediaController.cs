using Kotoba.Api.ErrorHandling;
using Kotoba.Api.Filters;
using Kotoba.Application.Authorization;
using Kotoba.Application.Curriculum;
using Kotoba.Application.Media;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Kotoba.Api.Controllers;

[ApiController]
[Route("api")]
[Authorize]
public sealed class MediaController(MediaUseCases media) : CurriculumControllerBase
{
    [HttpPost("admin/media")]
    [Authorize(Policy = Permissions.MediaUpload)]
    [ServiceFilter(typeof(SessionRequestFilter))]
    [RequestSizeLimit(53 * 1024 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = 52 * 1024 * 1024)]
    public async Task<IActionResult> Upload([FromForm] IFormFile? file, [FromForm] string? kind, CancellationToken ct)
    {
        if (file is null || Request.Form.Files.Count != 1) return ApiProblemResults.Problem(HttpContext, 400, "invalid_request", "One file is required.");
        if (file.Length > (kind == "ImportFile" ? 2L : 50L) * 1024 * 1024) return ApiProblemResults.Problem(HttpContext, 413, "media.too_large", "File is too large.");
        await using var stream = file.OpenReadStream();
        var result = await media.UploadAsync(Actor(), stream, file.FileName, kind, ct);
        return result.Error is null ? Created($"/api/admin/media/{((MediaView)result.Value!).Id}", result.Value) : MediaResponse(result);
    }
    [HttpGet("admin/media")]
    [Authorize(Policy = Permissions.MediaUpload)]
    public async Task<IActionResult> List([FromQuery] int? page, [FromQuery] int? pageSize, CancellationToken ct) => MediaResponse(await media.ListAsync(Actor(), Query(page, pageSize, null), ct));
    [HttpGet("admin/media/{id:guid}")]
    [Authorize(Policy = Permissions.MediaUpload)]
    public async Task<IActionResult> Metadata(Guid id, CancellationToken ct) => MediaResponse(await media.ReadAsync(Actor(), id, true, false, ct));
    [HttpGet("admin/media/{id:guid}/content")]
    [HttpHead("admin/media/{id:guid}/content")]
    [Authorize(Policy = Permissions.MediaUpload)]
    public async Task<IActionResult> EditorialContent(Guid id, CancellationToken ct) => MediaResponse(await media.ReadAsync(Actor(), id, true, true, ct));
    [HttpGet("media/{id:guid}/content")]
    [HttpHead("media/{id:guid}/content")]
    [Authorize(Policy = Permissions.LearningUse)]
    public async Task<IActionResult> Content(Guid id, CancellationToken ct) => MediaResponse(await media.ReadAsync(Actor(), id, false, true, ct));
    [HttpGet("admin/lessons/{id:guid}/media")]
    [Authorize(Policy = Permissions.ContentDraftWrite)]
    public async Task<IActionResult> Lesson(Guid id, CancellationToken ct) => MediaResponse(await media.LessonAsync(id, false, true, ct));
    [HttpGet("admin/kanji-lessons/{id:guid}/media")]
    [Authorize(Policy = Permissions.ContentDraftWrite)]
    public async Task<IActionResult> KanjiLesson(Guid id, CancellationToken ct) => MediaResponse(await media.LessonAsync(id, true, true, ct));
    [HttpPut("admin/lessons/{id:guid}/media")]
    [Authorize(Policy = Permissions.MediaUpload)]
    [ServiceFilter(typeof(SessionRequestFilter))]
    public async Task<IActionResult> SaveLesson(Guid id, MediaInput input, CancellationToken ct) => MediaResponse(await media.SaveAsync(Actor(), id, false, input, ct));
    [HttpPut("admin/kanji-lessons/{id:guid}/media")]
    [Authorize(Policy = Permissions.MediaUpload)]
    [ServiceFilter(typeof(SessionRequestFilter))]
    public async Task<IActionResult> SaveKanjiLesson(Guid id, MediaInput input, CancellationToken ct) => MediaResponse(await media.SaveAsync(Actor(), id, true, input, ct));
    [HttpGet("lessons/{id:guid}/media")]
    [Authorize(Policy = Permissions.LearningUse)]
    public async Task<IActionResult> LearningLesson(Guid id, CancellationToken ct) => MediaResponse(await media.LessonAsync(id, false, false, ct));
    [HttpGet("kanji-lessons/{id:guid}/media")]
    [Authorize(Policy = Permissions.LearningUse)]
    public async Task<IActionResult> LearningKanjiLesson(Guid id, CancellationToken ct) => MediaResponse(await media.LessonAsync(id, true, false, ct));
    private IActionResult MediaResponse(CurriculumResult result)
    {
        if (result.Value is MediaDownload download)
        {
            Response.Headers["X-Content-Type-Options"] = "nosniff";
            return File(download.Stream, download.ContentType, download.Name, enableRangeProcessing: true);
        }
        if (result.Error is "media.too_large" or "media.unsupported_file") return ApiProblemResults.Problem(HttpContext, result.Error == "media.too_large" ? 413 : 415, result.Error, "File was rejected.");
        return Respond(result);
    }
}
