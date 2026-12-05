using System.Security.Claims;
using KnowledgeVineAPI.Services.Portal;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace KnowledgeVineAPI.Controllers;

[ApiController, Authorize, Route("portal/reports"), ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class PortalReportsController(PortalReportService reports) : ControllerBase
{
    private Guid Actor => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    [HttpGet("admin"), Authorize(Policy = "PortalAdmin")]
    public Task<IActionResult> Admin(CancellationToken ct, int? year = null, int? term = null) => Handle(async () => Ok(await reports.List(Actor, true, year, term, ct)));
    [HttpGet("parent"), Authorize(Policy = "PortalParent")]
    public Task<IActionResult> Parent(CancellationToken ct) => Handle(async () => Ok(await reports.List(Actor, false, null, null, ct)));
    [HttpPost("upload"), Authorize(Policy = "PortalAdmin"), ValidateAntiForgeryToken, EnableRateLimiting("portal-report"),
     RequestSizeLimit(11 * 1024 * 1024), RequestFormLimits(MultipartBodyLengthLimit = 11 * 1024 * 1024, MemoryBufferThreshold = 11 * 1024 * 1024)]
    public Task<IActionResult> Upload([FromForm] ReportUploadInput input, [FromForm] IFormFile file, CancellationToken ct) => Handle(async () => Ok(await reports.Upload(Actor, input, file, ct)));
    [HttpPost("{id:guid}/publish"), Authorize(Policy = "PortalAdmin"), ValidateAntiForgeryToken, RequestSizeLimit(4096)]
    public Task<IActionResult> Publish(Guid id, ReportActionInput input, CancellationToken ct) => Handle(async () => Ok(await reports.Publish(Actor, id, input, ct)));
    [HttpPost("{id:guid}/withdraw"), Authorize(Policy = "PortalAdmin"), ValidateAntiForgeryToken, RequestSizeLimit(4096)]
    public Task<IActionResult> Withdraw(Guid id, ReportActionInput input, CancellationToken ct) => Handle(async () => Ok(await reports.Withdraw(Actor, id, input.ExpectedVersion, ct)));
    [HttpPut("{id:guid}/title"), Authorize(Policy = "PortalAdmin"), ValidateAntiForgeryToken, RequestSizeLimit(4096)]
    public Task<IActionResult> Title(Guid id, ReportTitleInput input, CancellationToken ct) => Handle(async () => Ok(await reports.Title(Actor, id, input, ct)));
    [HttpGet("files/{id:guid}/{variant}")]
    public Task<IActionResult> FileContent(Guid id, string variant, CancellationToken ct) => Handle(async () =>
    {
        if (variant is not ("view" or "download")) return NotFound();
        var media = await reports.Media(Actor, id, ct);
        var stream = new FileStream(media.Path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
        Response.Headers.CacheControl = "private, no-store";
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        Response.Headers["Referrer-Policy"] = "no-referrer";
        if (variant == "view") Response.Headers.ContentDisposition = $"inline; filename=\"{media.Filename}\"";
        Response.Headers.ContentSecurityPolicy = "sandbox allow-downloads; default-src 'none'; base-uri 'none'; form-action 'none'";
        return File(stream, "application/pdf", variant == "download" ? media.Filename : null, enableRangeProcessing: true);
    });
    private async Task<IActionResult> Handle(Func<Task<IActionResult>> action)
    {
        try { return await action(); }
        catch (ReportException e) { return StatusCode(e.Status, new { message = e.Message }); }
        catch (DbUpdateConcurrencyException) { return Conflict(new { message = "This report changed. Refresh before continuing." }); }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: "23514" or "23505" or "42501" }) { return Conflict(new { message = "The report, student or download window changed. Refresh before continuing." }); }
        catch (FileNotFoundException) { return NotFound(new { message = "This report has expired or is unavailable." }); }
        catch (DirectoryNotFoundException) { return NotFound(new { message = "This report has expired or is unavailable." }); }
    }
}
