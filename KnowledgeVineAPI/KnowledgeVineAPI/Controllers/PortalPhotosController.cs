using System.Security.Claims;
using KnowledgeVineAPI.Services.Portal;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace KnowledgeVineAPI.Controllers;
[ApiController,Authorize,Route("portal/photos"),ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
public sealed class PortalPhotosController(PortalPhotoService photos):ControllerBase {
 private Guid Actor=>Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
 [HttpGet("teacher"),Authorize(Policy="PortalTeacher")]public Task<IActionResult> Teacher(CancellationToken ct,int offset=0,string? status=null)=>Handle(async()=>Ok(await photos.List(Actor,"Teacher",offset,ct,status)));
 [HttpGet("parent"),Authorize(Policy="PortalParent")]public Task<IActionResult> Parent(CancellationToken ct,int offset=0)=>Handle(async()=>Ok(await photos.List(Actor,"Parent",offset,ct)));
 [HttpGet("admin"),Authorize(Policy="PortalAdmin")]public Task<IActionResult> Admin(CancellationToken ct,int offset=0,string? status=null)=>Handle(async()=>Ok(await photos.List(Actor,"Admin",offset,ct,status)));
 [HttpPost("draft"),Authorize(Policy="PortalTeacher"),ValidateAntiForgeryToken,EnableRateLimiting("portal-photo"),RequestSizeLimit(8192)]
 public Task<IActionResult> Draft(PhotoDraftRequest input,CancellationToken ct)=>Handle(async()=>Ok(await photos.Draft(Actor,input,ct)));
 [HttpPost("{id:guid}/files/{asset:guid}"),Authorize(Policy="PortalTeacher"),ValidateAntiForgeryToken,EnableRateLimiting("portal-photo"),RequestSizeLimit(16*1024*1024),RequestFormLimits(MultipartBodyLengthLimit=16*1024*1024,MemoryBufferThreshold=16*1024*1024)]
 public Task<IActionResult> Upload(Guid id,Guid asset,[FromForm]IFormFile file,[FromForm]int expectedVersion,CancellationToken ct)=>Handle(async()=>Ok(await photos.Upload(Actor,id,asset,expectedVersion,file,ct)));
 [HttpPost("{id:guid}/files/{asset:guid}/remove"),Authorize(Policy="PortalTeacher"),ValidateAntiForgeryToken]
 public Task<IActionResult> Remove(Guid id,Guid asset,PhotoActionRequest input,CancellationToken ct)=>Handle(async()=>Ok(await photos.Remove(Actor,id,asset,input.ExpectedVersion,ct)));
 [HttpPost("{id:guid}/submit"),Authorize(Policy="PortalTeacher"),ValidateAntiForgeryToken]
 public Task<IActionResult> Submit(Guid id,PhotoActionRequest input,CancellationToken ct)=>Handle(async()=>Ok(await photos.Decide(Actor,"Teacher",id,input with{Decision="submit"},ct)));
 [HttpPost("{id:guid}/review"),Authorize(Policy="PortalAdmin"),ValidateAntiForgeryToken]
 public Task<IActionResult> Review(Guid id,PhotoActionRequest input,CancellationToken ct)=>Handle(async()=>Ok(await photos.Decide(Actor,"Admin",id,input,ct)));
 [HttpPost("permissions/{child:guid}"),Authorize(Policy="PortalAdmin"),ValidateAntiForgeryToken,RequestSizeLimit(4096)]
 public Task<IActionResult> Permission(Guid child,PhotoPermissionRequest input,CancellationToken ct)=>Handle(async()=>{await photos.Permission(Actor,child,input,ct);return NoContent();});
 [HttpGet("files/{asset:guid}/{variant}")]
 public Task<IActionResult> Media(Guid asset,string variant,CancellationToken ct)=>Handle(async()=>{
  if(variant is not("thumb" or "view" or "download"))return NotFound();
  var path=await photos.Media(Actor,asset,variant=="thumb",ct);
  // Open before returning: cleanup can safely unlink an already-authorised active transfer.
  var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete);
  Response.Headers.CacheControl="private, no-store";Response.Headers["X-Content-Type-Options"]="nosniff";
  return File(stream,"image/jpeg",variant=="download"?$"KnowledgeVine-{asset:N}.jpg":null,enableRangeProcessing:false);
 });
 private async Task<IActionResult> Handle(Func<Task<IActionResult>> action){try{return await action();}
  catch(PhotoException e){return StatusCode(e.Status,new{message=e.Message});}
  catch(DbUpdateConcurrencyException){return Conflict(new{message="This post or permission changed. Refresh before continuing."});}
  catch(DbUpdateException e) when(e.InnerException is PostgresException {SqlState:"23514" or "42501" or "23505"}){return Conflict(new{message="The photo, permissions or school week changed. Refresh and check the post."});}
  catch(FileNotFoundException){return NotFound(new{message="This photo has expired or is unavailable."});}
 }
}
