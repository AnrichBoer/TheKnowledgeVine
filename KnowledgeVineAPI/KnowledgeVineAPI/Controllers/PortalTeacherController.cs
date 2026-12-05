using System.Security.Claims;
using KnowledgeVineAPI.Services.Portal;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace KnowledgeVineAPI.Controllers;

[ApiController]
[Route("portal/teacher")]
[Authorize(Policy = "PortalTeacher")]
[AutoValidateAntiforgeryToken]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class PortalTeacherController(PortalTeacherService teacher, PortalWorkingCopyService drafts) : ControllerBase
{
    private Guid Actor => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    [HttpGet("students")]
    public Task<IActionResult> Students(DateOnly? date, CancellationToken ct)
        => Handle(async () => Ok(await teacher.WorklistAsync(Actor, date, ct)));
    [HttpGet("students/{id:guid}/note")]
    public Task<IActionResult> Note(Guid id, DateOnly? date, CancellationToken ct)
        => Handle(async () => Ok(await teacher.EditorAsync(Actor, id, date, ct)));
    [HttpPut("students/{id:guid}/note")]
    public Task<IActionResult> Save(Guid id, SaveTeacherNoteRequest input, CancellationToken ct)
        => Handle(async () => Ok(await teacher.SaveAsync(Actor, id, input, ct)));
    [HttpPut("students/{id:guid}/draft")]
    public Task<IActionResult> SaveDraft(Guid id, SaveWorkingCopyRequest input, CancellationToken ct)
        => Handle(async()=>Ok(await drafts.Save(Actor,id,input,ct)));
    [HttpPost("students/{id:guid}/draft/submit")]
    public Task<IActionResult> Submit(Guid id,WorkingCopyAction input,CancellationToken ct)
        => Handle(async()=>Ok(await drafts.Act(Actor,id,input,true,ct)));
    [HttpPost("students/{id:guid}/draft/discard")]
    public Task<IActionResult> Discard(Guid id,WorkingCopyAction input,CancellationToken ct)
        => Handle(async()=>Ok(await drafts.Act(Actor,id,input,false,ct)));
    private async Task<IActionResult> Handle(Func<Task<IActionResult>> action)
    {
        try { return await action(); }
        catch (PortalTeacherException e) { return StatusCode(e.Status, new { message = e.Message }); }
    }
}
