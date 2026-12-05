using System.Net;
using System.Net.Http.Json;
using KnowledgeVineAPI.Data;
using KnowledgeVineAPI.Models.Portal;
using KnowledgeVineAPI.Services.Portal;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ImageMagick;
using static KnowledgeVineAPI.Tests.PortalAuthHttpTests;

namespace KnowledgeVineAPI.Tests;
public class PortalPhotoTests {
 private const string Api="/portal/photos";
 private static async Task Login(AuthFixture t,PortalUser user){Assert.Equal(HttpStatusCode.OK,(await t.Login(user)).StatusCode);await t.Csrf();}
 private static void Tuesday(AuthFixture t)=>t.Factory.Clock.Set(new(2026,10,27,10,0,0,TimeSpan.Zero));
 private static async Task<Student> Child(AuthFixture t){await using var scope=t.Factory.Services.CreateAsyncScope();var db=scope.ServiceProvider.GetRequiredService<PortalDbContext>();var c=new Student{FirstName="Ava",LastName="Fictional",Teachers=[new(){TeacherUserId=t.Teacher.Id}]};db.Students.Add(c);await db.SaveChangesAsync();db.ParentStudents.Add(new(){ParentUserId=t.Parent.Id,StudentId=c.Id,LinkedByUserId=t.Admin.Id});await db.SaveChangesAsync();return c;}
 private static async Task Permit(AuthFixture t,Student c,bool family=true,bool group=true,int version=0){await Login(t,t.Admin);var r=await t.Client.PostAsJsonAsync(Api+"/permissions/"+c.Id,new PhotoPermissionRequest(family,group,"Fictional school permission form checked for this test.",version,true));Assert.True(r.StatusCode==HttpStatusCode.NoContent,await r.Content.ReadAsStringAsync());}
 private static PhotoDraftRequest Input(Student c,string audience="individual")=>new(Guid.NewGuid(),audience,audience=="individual"?c.Id:null,[c.Id],"A fictional classroom discovery.");
 private static async Task<PhotoCard> Draft(AuthFixture t,Student c,string audience="individual"){await Login(t,t.Teacher);var r=await t.Client.PostAsJsonAsync(Api+"/draft",Input(c,audience));Assert.True(r.IsSuccessStatusCode,await r.Content.ReadAsStringAsync());return(await r.Content.ReadFromJsonAsync<PhotoCard>())!;}
 private static byte[] Png(){using var image=new MagickImage(MagickColors.ForestGreen,80,60);return image.ToByteArray(MagickFormat.Png);}
 private static async Task<HttpResponseMessage> UploadRaw(AuthFixture t,PhotoCard p,Guid id,byte[] bytes){using var form=new MultipartFormDataContent();form.Add(new ByteArrayContent(bytes),"file","example.png");form.Add(new StringContent(p.Version.ToString()),"expectedVersion");return await t.Client.PostAsync(Api+$"/{p.Id}/files/{id}",form);}
 private static async Task<PhotoCard> Upload(AuthFixture t,PhotoCard p){var r=await UploadRaw(t,p,Guid.NewGuid(),Png());Assert.True(r.IsSuccessStatusCode,await r.Content.ReadAsStringAsync());return(await r.Content.ReadFromJsonAsync<PhotoCard>())!;}
 private static async Task<PhotoCard> Submit(AuthFixture t,PhotoCard p){var r=await t.Client.PostAsJsonAsync(Api+$"/{p.Id}/submit",new PhotoActionRequest(p.Version,ConfirmedSubjects:true));Assert.True(r.IsSuccessStatusCode,await r.Content.ReadAsStringAsync());return(await r.Content.ReadFromJsonAsync<PhotoCard>())!;}
 private static async Task<PhotoCard> Approve(AuthFixture t,PhotoCard p){await Login(t,t.Admin);var r=await t.Client.PostAsJsonAsync(Api+$"/{p.Id}/review",new PhotoActionRequest(p.Version,"approve",ConfirmedSubjects:true));Assert.True(r.IsSuccessStatusCode,await r.Content.ReadAsStringAsync());return(await r.Content.ReadFromJsonAsync<PhotoCard>())!;}
 [Theory][InlineData("2026-10-27T10:00:00Z","2026-11-01T22:00:00Z")][InlineData("2026-11-01T21:59:59Z","2026-11-01T22:00:00Z")][InlineData("2026-11-01T22:00:00Z","2026-11-08T22:00:00Z")]
 public void EndOfSundayUsesSouthAfricanWeek(string now,string expected)=>Assert.Equal(DateTimeOffset.Parse(expected),PortalSchoolTime.WeekExpiry(PortalSchoolTime.WeekStart(DateTimeOffset.Parse(now))));
 [PortalBootstrapFact]public async Task IndividualPhotosNeedPermissionExactReviewAndSixteenHourRelease(){
  await using var t=await AuthFixture.Create();Tuesday(t);var c=await Child(t);var draft=await Draft(t,c);draft=await Upload(t,draft);
  Assert.Equal(HttpStatusCode.BadRequest,(await t.Client.PostAsJsonAsync(Api+$"/{draft.Id}/submit",new PhotoActionRequest(draft.Version,ConfirmedSubjects:true))).StatusCode);
  await Permit(t,c);await Login(t,t.Teacher);var submitted=await Submit(t,draft);var approved=await Approve(t,submitted);
  Assert.Equal("approved",approved.Status);Assert.Equal(new DateTime(2026,10,27,14,0,0,DateTimeKind.Utc),approved.ReleaseAt);
  var photo=Assert.Single(approved.Photos);await Login(t,t.Parent);Assert.Empty((await t.Client.GetFromJsonAsync<PhotoWindow>(Api+"/parent"))!.Posts);
  Assert.Equal(HttpStatusCode.NotFound,(await t.Client.GetAsync(Api+$"/files/{photo.Id}/download")).StatusCode);
  t.Factory.Clock.Set(new(2026,10,27,14,0,0,TimeSpan.Zero));await Login(t,t.Parent);
  var visible=Assert.Single((await t.Client.GetFromJsonAsync<PhotoWindow>(Api+"/parent"))!.Posts);Assert.Empty(visible.SubjectIds);Assert.Equal("shared",visible.Status);
  var image=await t.Client.GetAsync(Api+$"/files/{photo.Id}/download");Assert.Equal(HttpStatusCode.OK,image.StatusCode);Assert.Equal("image/jpeg",image.Content.Headers.ContentType!.MediaType);Assert.Contains("attachment",image.Content.Headers.ContentDisposition!.ToString());Assert.True(image.Headers.CacheControl!.NoStore);
 }
 [PortalBootstrapFact]public async Task SundayExpiryBlocksEveryFileVariantBeforeWorkerDeletesThenReclaimsFiles(){
  await using var t=await AuthFixture.Create();Tuesday(t);var c=await Child(t);await Permit(t,c);var p=await Approve(t,await Submit(t,await Upload(t,await Draft(t,c))));var photo=Assert.Single(p.Photos);
  t.Factory.Clock.Set(new(2026,11,1,21,59,59,TimeSpan.Zero));await Login(t,t.Parent);Assert.Equal(HttpStatusCode.OK,(await t.Client.GetAsync(Api+$"/files/{photo.Id}/thumb")).StatusCode);
  t.Factory.Clock.Advance(TimeSpan.FromSeconds(1));await Login(t,t.Parent);foreach(var v in new[]{"thumb","view","download"})Assert.Equal(HttpStatusCode.NotFound,(await t.Client.GetAsync(Api+$"/files/{photo.Id}/{v}")).StatusCode);
  await using var scope=t.Factory.Services.CreateAsyncScope();var store=scope.ServiceProvider.GetRequiredService<PortalPhotoStore>();Assert.True(File.Exists(store.FileFor(photo.Id,false)));Assert.Equal(1,await scope.ServiceProvider.GetRequiredService<PortalPhotoCleanup>().Run(default));Assert.False(Directory.Exists(store.DirectoryFor(photo.Id)));
  Assert.Equal(0,await scope.ServiceProvider.GetRequiredService<PortalPhotoCleanup>().Run(default));
 }
 [PortalBootstrapFact]public async Task GroupSharingSnapshotsEnrolledAudienceAndPermissionRevocationImmediatelyBlocksMedia(){
  await using var t=await AuthFixture.Create();Tuesday(t);var subject=await Child(t);await Permit(t,subject);var p=await Approve(t,await Submit(t,await Upload(t,await Draft(t,subject,"group"))));
  // A family enrolled after approval does not inherit that prior group's audience.
  var newcomer=await Child(t);await using(var scope=t.Factory.Services.CreateAsyncScope()){var db=scope.ServiceProvider.GetRequiredService<PortalDbContext>();var old=await db.ParentStudents.SingleAsync(x=>x.ParentUserId==t.Parent.Id&&x.StudentId==subject.Id);db.ParentStudents.Remove(old);await db.SaveChangesAsync();}
  t.Factory.Clock.Set(new(2026,10,27,15,0,0,TimeSpan.Zero));await Login(t,t.Parent);Assert.Empty((await t.Client.GetFromJsonAsync<PhotoWindow>(Api+"/parent"))!.Posts);Assert.Equal(HttpStatusCode.NotFound,(await t.Client.GetAsync(Api+$"/files/{p.Photos[0].Id}/view")).StatusCode);
  await using(var scope=t.Factory.Services.CreateAsyncScope()){var db=scope.ServiceProvider.GetRequiredService<PortalDbContext>();db.ParentStudents.Add(new(){StudentId=subject.Id,ParentUserId=t.Parent.Id,LinkedByUserId=t.Admin.Id});await db.SaveChangesAsync();}
  await Login(t,t.Parent);Assert.Single((await t.Client.GetFromJsonAsync<PhotoWindow>(Api+"/parent"))!.Posts);
  await Permit(t,subject,true,false,1);await Login(t,t.Parent);Assert.Empty((await t.Client.GetFromJsonAsync<PhotoWindow>(Api+"/parent"))!.Posts);Assert.Equal(HttpStatusCode.NotFound,(await t.Client.GetAsync(Api+$"/files/{p.Photos[0].Id}/download")).StatusCode);
 }
 [PortalBootstrapFact]public async Task RetryCannotDuplicatePhotosOrChangeBytesAndReviewedAssetsAreImmutable(){
  await using var t=await AuthFixture.Create();Tuesday(t);var c=await Child(t);await Permit(t,c);var p=await Draft(t,c);var id=Guid.NewGuid();var bytes=Png();var first=await UploadRaw(t,p,id,bytes);Assert.True(first.IsSuccessStatusCode,await first.Content.ReadAsStringAsync());var saved=(await first.Content.ReadFromJsonAsync<PhotoCard>())!;
  var retry=await UploadRaw(t,p,id,bytes);Assert.True(retry.IsSuccessStatusCode,await retry.Content.ReadAsStringAsync());Assert.Single((await retry.Content.ReadFromJsonAsync<PhotoCard>())!.Photos);
  Assert.Equal(HttpStatusCode.Conflict,(await UploadRaw(t,saved,id,[1,2,3])).StatusCode);
  var submitted=await Submit(t,saved);Assert.Equal(HttpStatusCode.Conflict,(await UploadRaw(t,submitted,Guid.NewGuid(),bytes)).StatusCode);
  Assert.Equal(HttpStatusCode.Conflict,(await t.Client.PostAsJsonAsync(Api+$"/{submitted.Id}/files/{id}/remove",new PhotoActionRequest(submitted.Version))).StatusCode);
 }
 [PortalBootstrapFact]public async Task AdminCanRequestChangesAndWithdrawWithoutHoldingDailyReports(){
  await using var t=await AuthFixture.Create();Tuesday(t);var c=await Child(t);await Permit(t,c);var p=await Submit(t,await Upload(t,await Draft(t,c)));await Login(t,t.Admin);
  var returned=await t.Client.PostAsJsonAsync(Api+$"/{p.Id}/review",new PhotoActionRequest(p.Version,"changes_requested","Please choose a different picture."));Assert.True(returned.IsSuccessStatusCode,await returned.Content.ReadAsStringAsync());p=(await returned.Content.ReadFromJsonAsync<PhotoCard>())!;
  await Login(t,t.Teacher);Assert.Equal("changes_requested",Assert.Single((await t.Client.GetFromJsonAsync<PhotoWindow>(Api+"/teacher"))!.Posts).Status);
  p=await Approve(t,await Submit(t,p));await Login(t,t.Admin);var withdrawn=await t.Client.PostAsJsonAsync(Api+$"/{p.Id}/review",new PhotoActionRequest(p.Version,"withdraw"));Assert.True(withdrawn.IsSuccessStatusCode,await withdrawn.Content.ReadAsStringAsync());
  await Login(t,t.Parent);Assert.Equal(HttpStatusCode.NotFound,(await t.Client.GetAsync(Api+$"/files/{p.Photos[0].Id}/thumb")).StatusCode);
  await using var scope=t.Factory.Services.CreateAsyncScope();Assert.Empty(await scope.ServiceProvider.GetRequiredService<PortalDbContext>().DailyUpdates.ToArrayAsync());
 }
 [PortalBootstrapFact]public async Task CrossRoleAnonymousCsrfAndInvalidImageUploadsAreRejected(){
  await using var t=await AuthFixture.Create();Tuesday(t);var c=await Child(t);
  Assert.Equal(HttpStatusCode.Unauthorized,(await t.Client.GetAsync(Api+"/parent")).StatusCode);
  await Login(t,t.Parent);Assert.Equal(HttpStatusCode.Forbidden,(await t.Client.PostAsJsonAsync(Api+"/draft",Input(c))).StatusCode);
  var p=await Draft(t,c);Assert.Equal(HttpStatusCode.BadRequest,(await UploadRaw(t,p,Guid.NewGuid(),System.Text.Encoding.UTF8.GetBytes("<svg><script>alert(1)</script></svg>"))).StatusCode);
  await Login(t,t.Admin);Assert.Equal(HttpStatusCode.BadRequest,(await t.Client.PostAsJsonAsync(Api+"/permissions/"+c.Id,new PhotoPermissionRequest(true,true,"",0,false))).StatusCode);
  await Login(t,t.Parent);Assert.Equal(HttpStatusCode.Forbidden,(await t.Client.GetAsync(Api+"/teacher")).StatusCode);
 }
 [Fact]public void NativeWorkerDecodesHeicPrimaryStill(){
  var folder=Path.Combine(Path.GetTempPath(),"kv-photo-heic-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(folder);
  try{File.Copy(Path.Combine(AppContext.BaseDirectory,"Fixtures","synthetic.heic"),Path.Combine(folder,"incoming"));Assert.Equal(0,PortalPhotoStore.RunWorker(["--photo-process",folder]));using var image=new MagickImage(Path.Combine(folder,"photo.jpg"));Assert.Equal(80u,image.Width);Assert.Equal(MagickFormat.Jpeg,image.Format);}finally{Directory.Delete(folder,true);}
 }
 [Fact]public void NativeWorkerRemovesMetadataAndProducesBoundedJpegAndThumbnail(){
  var folder=Path.Combine(Path.GetTempPath(),"kv-photo-unit-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(folder);
  try{using(var image=new MagickImage(MagickColors.Gold,3000,1000)){image.SetAttribute("comment","PRIVATE TEST METADATA");image.Write(Path.Combine(folder,"incoming"),MagickFormat.Jpeg);}
   Assert.Equal(0,PortalPhotoStore.RunWorker(["--photo-process",folder]));using var full=new MagickImage(Path.Combine(folder,"photo.jpg"));using var thumb=new MagickImage(Path.Combine(folder,"thumb.jpg"));Assert.Equal(2560u,full.Width);Assert.True(thumb.Width<=640);Assert.Empty(full.ProfileNames);Assert.Null(full.GetAttribute("comment"));
  }finally{Directory.Delete(folder,true);}
 }
 [PortalBootstrapFact]public async Task CsrfMissingAndStudentDepartureBlockMutationsAndPublishedMedia(){
  await using var t=await AuthFixture.Create();Tuesday(t);var c=await Child(t);await Login(t,t.Teacher);t.Client.DefaultRequestHeaders.Remove("X-XSRF-TOKEN");
  Assert.Equal(HttpStatusCode.BadRequest,(await t.Client.PostAsJsonAsync(Api+"/draft",Input(c))).StatusCode);await t.Csrf();
  await Permit(t,c);var p=await Approve(t,await Submit(t,await Upload(t,await Draft(t,c))));t.Factory.Clock.Set(new(2026,10,27,15,0,0,TimeSpan.Zero));
  await using(var scope=t.Factory.Services.CreateAsyncScope()){var db=scope.ServiceProvider.GetRequiredService<PortalDbContext>();var child=await db.Students.SingleAsync(x=>x.Id==c.Id);child.IsActive=false;await db.SaveChangesAsync();}
  await Login(t,t.Parent);Assert.Empty((await t.Client.GetFromJsonAsync<PhotoWindow>(Api+"/parent"))!.Posts);Assert.Equal(HttpStatusCode.NotFound,(await t.Client.GetAsync(Api+$"/files/{p.Photos[0].Id}/view")).StatusCode);
 }
 [PortalBootstrapFact]public async Task StalePermissionReviewVersionsAndMissingFileCannotBeApproved(){
  await using var t=await AuthFixture.Create();Tuesday(t);var c=await Child(t);await Permit(t,c);await Login(t,t.Admin);
  Assert.Equal(HttpStatusCode.Conflict,(await t.Client.PostAsJsonAsync(Api+"/permissions/"+c.Id,new PhotoPermissionRequest(true,true,"Changed fictional record.",0,true))).StatusCode);
  var p=await Submit(t,await Upload(t,await Draft(t,c)));await Login(t,t.Admin);
  Assert.Equal(HttpStatusCode.Conflict,(await t.Client.PostAsJsonAsync(Api+$"/{p.Id}/review",new PhotoActionRequest(p.Version-1,"approve",ConfirmedSubjects:true))).StatusCode);
  Assert.Equal(HttpStatusCode.BadRequest,(await t.Client.PostAsJsonAsync(Api+$"/{p.Id}/review",new PhotoActionRequest(p.Version,"approve"))).StatusCode);
  await using(var scope=t.Factory.Services.CreateAsyncScope())File.Delete(scope.ServiceProvider.GetRequiredService<PortalPhotoStore>().FileFor(p.Photos[0].Id,false));
  Assert.Equal(HttpStatusCode.Conflict,(await t.Client.PostAsJsonAsync(Api+$"/{p.Id}/review",new PhotoActionRequest(p.Version,"approve",ConfirmedSubjects:true))).StatusCode);
 }
 [PortalBootstrapFact]public async Task AbandonedDraftFilesAreRemovedAfterTwentyFourHoursWithoutDeletingTheAudit(){
  await using var t=await AuthFixture.Create();Tuesday(t);var c=await Child(t);var p=await Upload(t,await Draft(t,c));var photo=p.Photos.Single();t.Factory.Clock.Advance(TimeSpan.FromHours(24));await Login(t,t.Teacher);
  Assert.Equal(HttpStatusCode.NotFound,(await t.Client.GetAsync(Api+$"/files/{photo.Id}/view")).StatusCode);
  await using var scope=t.Factory.Services.CreateAsyncScope();Assert.Equal(1,await scope.ServiceProvider.GetRequiredService<PortalPhotoCleanup>().Run(default));
  var db=scope.ServiceProvider.GetRequiredService<PortalDbContext>();Assert.NotNull(await db.PhotoAssets.SingleAsync(a=>a.Id==photo.Id));Assert.True(await db.PhotoEvents.AnyAsync(e=>e.PostId==p.Id));
 }
 [Theory][InlineData(MagickFormat.WebP)]
 public void NativeWorkerSupportsHeicAndWebpStillImages(MagickFormat format){
  var folder=Path.Combine(Path.GetTempPath(),"kv-photo-format-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(folder);
  try{using(var image=new MagickImage(MagickColors.Teal,80,60))image.Write(Path.Combine(folder,"incoming"),format);
   Assert.Equal(0,PortalPhotoStore.RunWorker(["--photo-process",folder]));using var jpeg=new MagickImage(Path.Combine(folder,"photo.jpg"));Assert.Equal(MagickFormat.Jpeg,jpeg.Format);Assert.Equal(80u,jpeg.Width);
  }finally{Directory.Delete(folder,true);}
 }

}
