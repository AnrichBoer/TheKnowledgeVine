using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;
using System.Text.Json;
using KnowledgeVineAPI.Data;
using KnowledgeVineAPI.Models.Portal;
using Microsoft.EntityFrameworkCore;

namespace KnowledgeVineAPI.Services.Portal;
public sealed record PhotoDraftRequest(Guid RequestId,string Audience,Guid? StudentId,Guid[] SubjectIds,[StringLength(300)]string Caption,int ExpectedVersion=0);
public sealed record PhotoActionRequest(int ExpectedVersion,string Decision="",string Feedback="",bool ConfirmedSubjects=false);
public sealed record PhotoPermissionRequest(bool FamilyAllowed,bool GroupAllowed,[Required,StringLength(500)]string Evidence,int ExpectedVersion,bool Verified);
public sealed record PhotoChild(Guid Id,string Name,bool FamilyAllowed,bool GroupAllowed,int PermissionVersion,string Evidence);
public sealed record PhotoFile(Guid Id,int Width,int Height,long Bytes);
public sealed record PhotoCard(Guid Id,Guid TeacherUserId,string TeacherName,string Audience,Guid? StudentId,string StudentName,Guid[] SubjectIds,string Caption,string Status,int Version,DateTime CreatedAt,DateTime ExpiresAt,DateTime? SubmittedAt,DateTime? ReleaseAt,string Feedback,bool PermissionsOk,PhotoFile[] Photos);
public sealed record PhotoWindow(DateTimeOffset ServerTime,DateOnly WeekStart,DateTimeOffset ExpiresAt,PhotoChild[] Children,PhotoCard[] Posts,int? NextOffset,int CleanupPending=0);
public sealed class PortalPhotoService(PortalDbContext db,TimeProvider clock,PortalPhotoStore store){
 private DateTime Now=>clock.GetUtcNow().UtcDateTime;
 private static PhotoException Missing()=>new(404,"This photo is unavailable or your access changed. Refresh the page.");
 private static PhotoException Conflict()=>new(409,"This photo post changed. Refresh before continuing.");
 private async Task<bool> Ready(Guid actor,string role,CancellationToken ct)=>await (from u in db.Users join ur in db.UserRoles on u.Id equals ur.UserId join r in db.Roles on ur.RoleId equals r.Id where u.Id==actor&&u.IsActive&&u.EmailConfirmed&&u.PasswordHash!=null&&u.PasswordHash!=""&&r.Name==role select u.Id).AnyAsync(ct);
 private async Task Require(Guid actor,string role,CancellationToken ct){if(!await Ready(actor,role,ct))throw new PhotoException(403,"Active portal access is required.");}
 private IQueryable<Student> Children(Guid actor,string role){var q=db.Students.AsNoTracking().Where(s=>s.IsActive);return role=="Admin"?q:role=="Teacher"?q.Where(s=>db.StudentTeachers.Any(t=>t.StudentId==s.Id&&t.TeacherUserId==actor)):q.Where(s=>db.ParentStudents.Any(p=>p.StudentId==s.Id&&p.ParentUserId==actor));}
 private async Task<bool> Allowed(PhotoPost p,CancellationToken ct){var ids=p.SubjectIds;if(ids.Length==0)return false;var count=await (from s in db.Students join permission in db.PhotoPermissions on s.Id equals permission.StudentId where ids.Contains(s.Id)&&s.IsActive&&(p.Audience=="group"?permission.GroupAllowed:permission.FamilyAllowed) select s.Id).CountAsync(ct);return count==ids.Distinct().Count();}
 private async Task Subjects(Guid actor,PhotoDraftRequest input,CancellationToken ct){
  if(input.RequestId==Guid.Empty||input.Caption==null||input.Caption.Length>300||input.SubjectIds==null||input.SubjectIds.Length is <1 or >20||input.SubjectIds.Distinct().Count()!=input.SubjectIds.Length||input.SubjectIds.Contains(Guid.Empty)||input.Audience is not("individual" or "group")||(input.Audience=="individual"?(input.StudentId==null||input.SubjectIds.Length!=1||input.SubjectIds[0]!=input.StudentId):input.StudentId!=null))throw new PhotoException(400,"Choose the audience and identify every child in the photos. Individual photos must show only the selected child.");
  if(await Children(actor,"Teacher").CountAsync(s=>input.SubjectIds.Contains(s.Id),ct)!=input.SubjectIds.Length)throw Missing();
 }
 private async Task<PhotoPost> Lock(Guid actor,Guid id,bool admin,int version,CancellationToken ct){
  await db.Users.FromSqlInterpolated($"SELECT * FROM users WHERE id={actor} FOR SHARE").AsNoTracking().SingleOrDefaultAsync(ct);await Require(actor,admin?"Admin":"Teacher",ct);
  var p=await db.PhotoPosts.FromSqlInterpolated($"SELECT * FROM photo_posts WHERE id={id} FOR UPDATE").SingleOrDefaultAsync(ct)??throw Missing();
  if((!admin&&p.TeacherUserId!=actor)||p.ExpiresAt<=Now||(!admin&&p.Status is "draft" or "changes_requested"&&p.CreatedAt.AddHours(24)<=Now))throw Missing();if(version>0&&p.Version!=version)throw Conflict();
  foreach(var child in p.SubjectIds.Order())await db.Students.FromSqlInterpolated($"SELECT * FROM students WHERE id={child} FOR SHARE").AsNoTracking().SingleOrDefaultAsync(ct);
  if(!admin&&await Children(actor,"Teacher").CountAsync(s=>p.SubjectIds.Contains(s.Id),ct)!=p.SubjectIds.Length)throw Missing();return p;
 }
 private void Audit(Guid actor,string kind,PhotoPost? p=null,Guid? student=null,object? content=null){db.PhotoEvents.Add(new(){ActorId=actor,Kind=kind,PostId=p?.Id,StudentId=student,ContentJson=JsonSerializer.Serialize(content??new{p?.Version,p?.Caption,p?.Audience,p?.SubjectIds,p?.Status,p?.Feedback})});}
 private async Task<PhotoCard> Card(PhotoPost p,string role,CancellationToken ct){
  var assets=await db.PhotoAssets.AsNoTracking().Where(a=>a.PostId==p.Id&&a.RemovedAt==null&&a.DeletedAt==null).OrderBy(a=>a.CreatedAt).Select(a=>new PhotoFile(a.Id,a.Width,a.Height,a.Bytes)).ToArrayAsync(ct);
  var teacher=await db.Users.Where(u=>u.Id==p.TeacherUserId).Select(u=>u.FirstName+" "+u.LastName).SingleAsync(ct);
  var student=p.StudentId==null?"":await db.Students.Where(s=>s.Id==p.StudentId).Select(s=>s.FirstName+" "+s.LastName).SingleAsync(ct);
  return new(p.Id,p.TeacherUserId,teacher,p.Audience,p.StudentId,student,role=="Parent"?[]:p.SubjectIds,p.Caption,(p.ExpiresAt<=Now||p.Status is "draft" or "changes_requested"&&p.CreatedAt.AddHours(24)<=Now)?"expired":p.Status=="approved"?(p.ReleaseAt>Now?"approved":"shared"):p.Status,p.Version,p.CreatedAt,p.ExpiresAt,p.SubmittedAt,p.ReleaseAt,role=="Parent"?"":p.Feedback,await Allowed(p,ct),assets);
 }
 internal async Task<bool> HasNotificationContent(Guid actor,DateTime from,DateTime to,CancellationToken ct){
  if(!await Ready(actor,"Parent",ct))return false;var week=PortalSchoolTime.WeekStart(clock.GetUtcNow());
  var ids=await Children(actor,"Parent").Select(s=>s.Id).ToArrayAsync(ct);
  var posts=await db.PhotoPosts.AsNoTracking().Where(p=>p.WeekStart==week&&p.Status=="approved"&&p.ReleaseAt<=Now&&p.ReleaseAt>=from&&p.ReleaseAt<to&&p.ExpiresAt>Now&&p.AudienceIds.Any(id=>ids.Contains(id))).ToArrayAsync(ct);
  foreach(var post in posts){
   if(!await Allowed(post,ct))continue;
   var assets=await db.PhotoAssets.AsNoTracking().Where(a=>a.PostId==post.Id&&a.RemovedAt==null&&a.DeletedAt==null&&a.ExpiresAt>Now).Select(a=>a.Id).ToArrayAsync(ct);
   if(assets.Any(id=>File.Exists(store.FileFor(id,false))))return true;
  }return false;
 }
 public async Task<PhotoWindow> List(Guid actor,string role,int offset,CancellationToken ct,string? status=null){
  await Require(actor,role,ct);if(offset is <0 or >5000)throw new PhotoException(400,"Choose a valid page.");var now=clock.GetUtcNow();var week=PortalSchoolTime.WeekStart(now);
  var children=await (from s in Children(actor,role) join p in db.PhotoPermissions.AsNoTracking() on s.Id equals p.StudentId into perms from p in perms.DefaultIfEmpty() orderby s.FirstName,s.LastName select new PhotoChild(s.Id,s.FirstName+" "+s.LastName,p!=null&&p.FamilyAllowed,p!=null&&p.GroupAllowed,p==null?0:p.Version,role=="Admin"&&p!=null?p.Evidence:"")).ToArrayAsync(ct);
  var query=db.PhotoPosts.AsNoTracking().Where(p=>p.WeekStart==week&&p.ExpiresAt>Now);
  if(role=="Teacher")query=query.Where(p=>p.TeacherUserId==actor);
  if(role=="Parent"){
   var ids=children.Select(c=>c.Id).ToArray();query=query.Where(p=>p.Status=="approved"&&p.ReleaseAt<=Now&&p.AudienceIds.Any(id=>ids.Contains(id)));
  }
  if(status!=null&&status!="all") {
   if(role=="Parent"||status is not("pending" or "draft" or "changes_requested" or "approved" or "shared" or "withdrawn"))throw new PhotoException(400,"Choose a valid photo filter.");
   query=status=="shared"?query.Where(p=>p.Status=="approved"&&p.ReleaseAt<=Now):status=="approved"?query.Where(p=>p.Status=="approved"&&p.ReleaseAt>Now):query.Where(p=>p.Status==status);
  }
  var rows=await query.OrderByDescending(p=>p.CreatedAt).ThenBy(p=>p.Id).Skip(offset).Take(21).ToArrayAsync(ct);var cards=new List<PhotoCard>();
  foreach(var p in rows.Take(20)){
   if(role=="Teacher"&&await Children(actor,role).CountAsync(s=>p.SubjectIds.Contains(s.Id),ct)!=p.SubjectIds.Length)continue;
   if(role=="Parent"&&!await Allowed(p,ct))continue;cards.Add(await Card(p,role,ct));
  }
  var cleanup=role=="Admin"?await db.PhotoAssets.CountAsync(a=>a.DeletedAt==null&&(a.ExpiresAt<=Now||a.RemovedAt!=null||db.PhotoPosts.Any(p=>p.Id==a.PostId&&(p.Status=="withdrawn"||((p.Status=="draft"||p.Status=="changes_requested")&&p.CreatedAt.AddHours(24)<=Now)))),ct):0;
  return new(now,week,PortalSchoolTime.WeekExpiry(week),children,cards.ToArray(),rows.Length>20?offset+20:null,cleanup);
 }
 public async Task<PhotoCard> Draft(Guid actor,PhotoDraftRequest input,CancellationToken ct){
  await Require(actor,"Teacher",ct);await Subjects(actor,input,ct);await using var tx=await db.Database.BeginTransactionAsync(ct);
  // A transaction-scoped request lock serialises retries of the same UUID, including first insert.
  await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({input.RequestId.ToString()},7821))",ct);
  var p=await db.PhotoPosts.SingleOrDefaultAsync(p=>p.Id==input.RequestId,ct);
  if(p==null){if(input.ExpectedVersion!=0)throw Conflict();if(await db.PhotoPosts.CountAsync(p=>p.TeacherUserId==actor&&p.WeekStart==PortalSchoolTime.WeekStart(clock.GetUtcNow()),ct)>=100)throw new PhotoException(429,"Weekly photo-post limit reached. Contact the administrator.");p=new(){Id=input.RequestId,TeacherUserId=actor,UpdatedByUserId=actor,Audience=input.Audience,StudentId=input.StudentId,SubjectIds=input.SubjectIds,Caption=input.Caption.Trim()};db.PhotoPosts.Add(p);}
  else{
   if(p.TeacherUserId!=actor||p.ExpiresAt<=Now)throw Missing();
   if(input.ExpectedVersion==0&&p.Audience==input.Audience&&p.StudentId==input.StudentId&&p.Caption==input.Caption.Trim()&&p.SubjectIds.SequenceEqual(input.SubjectIds)){var repeat=await Card(p,"Teacher",ct);await tx.CommitAsync(ct);return repeat;}
   p=await Lock(actor,p.Id,false,input.ExpectedVersion,ct);if(p.Status is not("draft" or "changes_requested"))throw Conflict();
   p.Audience=input.Audience;p.StudentId=input.StudentId;p.SubjectIds=input.SubjectIds;p.Caption=input.Caption.Trim();p.Status="draft";p.UpdatedByUserId=actor;
  }
  await db.SaveChangesAsync(ct);await db.Entry(p).ReloadAsync(ct);Audit(actor,"draft",p);await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return await Card(p,"Teacher",ct);
 }
 public async Task<PhotoCard> Upload(Guid actor,Guid id,Guid assetId,int version,IFormFile file,CancellationToken ct){
  if(assetId==Guid.Empty||file.Length is <1||file.Length>PortalPhotoStore.MaxUpload)throw new PhotoException(413,"Choose a photo smaller than 15 MB.");
  await using var tx=await db.Database.BeginTransactionAsync(ct);var p=await Lock(actor,id,false,0,ct);
  if(version<1)throw Conflict();
  if(p.Status is not("draft" or "changes_requested"))throw Conflict();
  var existing=await db.PhotoAssets.AsNoTracking().SingleOrDefaultAsync(a=>a.Id==assetId,ct);
  if(existing!=null){if(existing.PostId!=id||existing.RemovedAt!=null||existing.DeletedAt!=null)throw Conflict();await using var src=file.OpenReadStream();var hash=Convert.ToHexStringLower(await SHA256.HashDataAsync(src,ct));if(hash!=existing.UploadSha256)throw Conflict();await tx.CommitAsync(ct);return await Card(p,"Teacher",ct);}
  if(p.Version!=version)throw Conflict();
  if(await db.PhotoAssets.CountAsync(a=>a.PostId==id&&a.RemovedAt==null,ct)>=5)throw new PhotoException(400,"Keep up to five photos in one post.");
  if((await db.PhotoAssets.Where(a=>a.DeletedAt==null).SumAsync(a=>(long?)a.Bytes,ct)??0)>1024L*1024*1024-20*1024*1024)throw new PhotoException(507,"School photo storage is full. Please contact the administrator.");
  var created=false;try{
   await using var input=file.OpenReadStream();var result=await store.Process(assetId,input,ct);created=true;
   if(p.ExpiresAt<=Now)throw Missing();db.PhotoAssets.Add(new(){Id=assetId,PostId=id,UploadSha256=result.Hash,Width=result.Image.Width,Height=result.Image.Height,Bytes=result.Image.Bytes});
   p.Status="draft";p.UpdatedByUserId=actor;db.Entry(p).Property(x=>x.Status).IsModified=true;await db.SaveChangesAsync(ct);await db.Entry(p).ReloadAsync(ct);Audit(actor,"upload",p,content:new{assetId});await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return await Card(p,"Teacher",ct);
  }catch{if(created)store.Delete(assetId);throw;}
 }
 public async Task<PhotoCard> Remove(Guid actor,Guid id,Guid assetId,int version,CancellationToken ct){
  await using var tx=await db.Database.BeginTransactionAsync(ct);var p=await Lock(actor,id,false,version,ct);if(p.Status is not("draft" or "changes_requested"))throw Conflict();var asset=await db.PhotoAssets.SingleOrDefaultAsync(a=>a.Id==assetId&&a.PostId==id&&a.DeletedAt==null,ct)??throw Missing();asset.RemovedAt=Now;p.Status="draft";p.UpdatedByUserId=actor;db.Entry(p).Property(x=>x.Status).IsModified=true;await db.SaveChangesAsync(ct);await db.Entry(p).ReloadAsync(ct);Audit(actor,"remove",p,content:new{assetId});await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return await Card(p,"Teacher",ct);
 }
 public async Task<PhotoCard> Decide(Guid actor,string role,Guid id,PhotoActionRequest input,CancellationToken ct){
  await using var tx=await db.Database.BeginTransactionAsync(ct);var p=await Lock(actor,id,role=="Admin",input.ExpectedVersion,ct);
  if(role=="Teacher"){
   if(input.Decision!="submit"||p.Status is not("draft" or "changes_requested")||!input.ConfirmedSubjects)throw new PhotoException(400,"Check the photos and confirm every visible child is identified before submitting.");
   if(!await Allowed(p,ct))throw new PhotoException(400,"The school must record the required photo-sharing permission for every child first.");
   p.Status="pending";
  }else{
   if(input.Decision is not("approve" or "changes_requested" or "withdraw"))throw new PhotoException(400,"Choose a valid review action.");
   if(input.Decision!="withdraw"&&p.Status!="pending")throw Conflict();
   if(input.Decision=="changes_requested"&&(string.IsNullOrWhiteSpace(input.Feedback)||input.Feedback.Length>500))throw new PhotoException(400,"Explain the changes requested in up to 500 characters.");
   if(input.Decision=="approve"&&!input.ConfirmedSubjects)throw new PhotoException(400,"Confirm that you checked every photo and its sharing audience.");
   if(input.Decision=="approve"&&await db.PhotoAssets.Where(a=>a.PostId==id&&a.RemovedAt==null&&a.DeletedAt==null).AnyAsync(ct)==false)throw new PhotoException(409,"This post has no available photos.");
   if(input.Decision=="approve"){var files=await db.PhotoAssets.Where(a=>a.PostId==id&&a.RemovedAt==null&&a.DeletedAt==null).Select(a=>a.Id).ToArrayAsync(ct);if(files.Any(file=>!File.Exists(store.FileFor(file,false))||!File.Exists(store.FileFor(file,true))))throw new PhotoException(409,"A photo file is missing. Request replacement photos before approval.");}
   if(input.Decision=="approve"&&!await Allowed(p,ct))throw new PhotoException(409,"Photo-sharing permission or enrolment changed. Request changes or withdraw this post.");
   p.Status=input.Decision=="approve"?"approved":input.Decision=="withdraw"?"withdrawn":"changes_requested";p.Feedback=input.Decision=="changes_requested"?input.Feedback.Trim():"";
  }
  p.UpdatedByUserId=actor;await db.SaveChangesAsync(ct);await db.Entry(p).ReloadAsync(ct);
  var ids=await db.PhotoAssets.Where(a=>a.PostId==id&&a.RemovedAt==null&&a.DeletedAt==null).Select(a=>a.Id).ToArrayAsync(ct);
  Audit(actor,input.Decision,p,content:new{p.Version,p.Caption,p.Audience,p.SubjectIds,p.Status,p.Feedback,AssetIds=ids,p.ReleaseAt});await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return await Card(p,role,ct);
 }
 public async Task Permission(Guid actor,Guid child,PhotoPermissionRequest input,CancellationToken ct){
  await using var tx=await db.Database.BeginTransactionAsync(ct);
  await RecordPermission(actor,child,input,ct);await tx.CommitAsync(ct);
 }
 // Student creation and its initial permission must commit or roll back together.
 internal async Task RecordPermission(Guid actor,Guid child,PhotoPermissionRequest input,CancellationToken ct){
  if(db.Database.CurrentTransaction==null)throw new InvalidOperationException("A photo permission write requires a transaction.");
  if(!input.Verified||string.IsNullOrWhiteSpace(input.Evidence)||input.Evidence.Length>500)throw new PhotoException(400,"Confirm the school's recorded permission and describe its source (up to 500 characters).");
  await Require(actor,"Admin",ct);
  if(await db.Students.FromSqlInterpolated($"SELECT * FROM students WHERE id={child} FOR UPDATE").SingleOrDefaultAsync(ct)==null)throw Missing();
  var row=await db.PhotoPermissions.SingleOrDefaultAsync(p=>p.StudentId==child,ct);
  if((row?.Version??0)!=input.ExpectedVersion)throw Conflict();
  if(row==null){row=new(){StudentId=child};db.PhotoPermissions.Add(row);}row.FamilyAllowed=input.FamilyAllowed;row.GroupAllowed=input.GroupAllowed;row.Evidence=input.Evidence.Trim();row.RecordedByUserId=actor;
  await db.SaveChangesAsync(ct);Audit(actor,"permission",student:child,content:new{row.FamilyAllowed,row.GroupAllowed,row.Evidence});await db.SaveChangesAsync(ct);
 }
 public async Task<string> Media(Guid actor,Guid assetId,bool thumb,CancellationToken ct){
  var asset=await db.PhotoAssets.AsNoTracking().SingleOrDefaultAsync(a=>a.Id==assetId&&a.RemovedAt==null&&a.DeletedAt==null&&a.ExpiresAt>Now,ct)??throw Missing();
  var post=await db.PhotoPosts.AsNoTracking().SingleAsync(p=>p.Id==asset.PostId,ct);if(post.Status=="withdrawn"||post.ExpiresAt<=Now||(post.Status is "draft" or "changes_requested"&&post.CreatedAt.AddHours(24)<=Now))throw Missing();
  var admin=await Ready(actor,"Admin",ct);var teacher=post.TeacherUserId==actor&&await Ready(actor,"Teacher",ct)&&await Children(actor,"Teacher").CountAsync(s=>post.SubjectIds.Contains(s.Id),ct)==post.SubjectIds.Length;
  if(!admin&&!teacher){
   if(!await Ready(actor,"Parent",ct)||post.Status!="approved"||post.ReleaseAt==null||post.ReleaseAt>Now||!await Allowed(post,ct)||!await Children(actor,"Parent").AnyAsync(s=>post.AudienceIds.Contains(s.Id),ct))throw Missing();
  }
  var path=store.FileFor(assetId,thumb);if(!File.Exists(path))throw Missing();return path;
 }
}
