using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using KnowledgeVineAPI.Services.Portal;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace KnowledgeVineAPI.Controllers;

[ApiController,Authorize,AutoValidateAntiforgeryToken]
[ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
[RequestSizeLimit(8192)]
public sealed class PortalParentMessagesController(PortalParentMessageService notes) : ControllerBase
{
    private Guid Actor=>Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    [HttpGet("portal/parent/children/{child:guid}/parent-notes"),Authorize(Policy="PortalParent")]
    public Task<IActionResult> Parent(Guid child,int offset,CancellationToken ct)=>Handle(async()=>Ok(await notes.ParentAsync(Actor,child,offset,ct)));
    [HttpPost("portal/parent/children/{child:guid}/parent-notes"),Authorize(Policy="PortalParent"),EnableRateLimiting("portal-parent-note")]
    public Task<IActionResult> Send(Guid child,SendParentMessageRequest input,CancellationToken ct)=>Handle(async()=>Ok(await notes.SendAsync(Actor,child,input,ct)));
    [HttpPost("portal/parent/parent-notes/{id:guid}/cancel"),Authorize(Policy="PortalParent")]
    public Task<IActionResult> Cancel(Guid id,ParentMessageDecision input,CancellationToken ct)=>Handle(async()=>Ok(await notes.DecideAsync(Actor,id,input.ExpectedVersion,false,ct)));
    [HttpGet("portal/teacher/parent-notes"),Authorize(Policy="PortalTeacher")]
    public Task<IActionResult> Teacher(CancellationToken ct,string view="outstanding",int offset=0)=>Handle(async()=>Ok(await notes.StaffAsync(Actor,false,view,offset,ct)));
    [HttpPost("portal/teacher/parent-notes/{id:guid}/review"),Authorize(Policy="PortalTeacher")]
    public Task<IActionResult> Review(Guid id,ParentMessageDecision input,CancellationToken ct)=>Handle(async()=>Ok(await notes.DecideAsync(Actor,id,input.ExpectedVersion,true,ct)));
    [HttpGet("portal/admin/parent-notes"),Authorize(Policy="PortalAdmin")]
    public Task<IActionResult> Admin(CancellationToken ct,string view="outstanding",int offset=0)=>Handle(async()=>Ok(await notes.StaffAsync(Actor,true,view,offset,ct)));
    private async Task<IActionResult> Handle(Func<Task<IActionResult>> action) {
        try {return await action();} catch(ParentMessageException e) {return StatusCode(e.Status,new {message=e.Message});}
        catch(DbUpdateConcurrencyException) {return Conflict(new {message="This note changed. Refresh its status before continuing."});}
    }
}
