using System.Security.Claims;
using KnowledgeVineAPI.Services.Portal;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace KnowledgeVineAPI.Controllers;

[ApiController,Route("portal/notifications"),Authorize(Policy="PortalParent"),AutoValidateAntiforgeryToken,ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
public sealed class PortalNotificationsController(PortalNotificationService alerts):ControllerBase
{
    private Guid Actor=>Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private Guid? Device=>alerts.ReadDevice(Request.Cookies[PortalNotificationService.DeviceCookie]);
    [HttpGet("preferences")]public Task<IActionResult> Preferences(CancellationToken ct)=>Handle(async()=>Ok(await alerts.Settings(Actor,Device,ct)));
    [HttpPut("preferences")]public Task<IActionResult> Save(NotificationPreferenceRequest input,CancellationToken ct)=>Handle(async()=>Ok(await alerts.Save(Actor,Device,input,ct)));
    [HttpPost("subscription")]public Task<IActionResult> Subscribe(PushRegistration input,CancellationToken ct)=>Handle(async()=>{
        var id=await alerts.Subscribe(Actor,input,ct);Response.Cookies.Append(PortalNotificationService.DeviceCookie,alerts.ProtectDevice(id),new CookieOptions{HttpOnly=true,Secure=Request.IsHttps,SameSite=SameSiteMode.Strict,Path="/",MaxAge=TimeSpan.FromDays(365)});return Ok(await alerts.Settings(Actor,id,ct));});
    [HttpPost("disable-all")]public Task<IActionResult> Disable(CancellationToken ct)=>Handle(async()=>{await alerts.DisableAll(Actor,ct);Response.Cookies.Delete(PortalNotificationService.DeviceCookie);return Ok(await alerts.Settings(Actor,null,ct));});
    private async Task<IActionResult> Handle(Func<Task<IActionResult>> action){try{return await action();}catch(PortalNotificationException e){return StatusCode(e.Status,new{message=e.Message});}}
}
