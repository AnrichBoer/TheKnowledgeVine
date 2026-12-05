using System.Net;
using System.Net.Http.Json;
using System.Text;
using KnowledgeVineAPI.Data;
using KnowledgeVineAPI.Models.Portal;
using KnowledgeVineAPI.Services.Portal;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static KnowledgeVineAPI.Tests.PortalAuthHttpTests;

namespace KnowledgeVineAPI.Tests;

public sealed class PortalReportTests
{
    private const string Api = "/portal/reports";
    internal static byte[] Pdf(string catalogExtra = "", string extraObject = "", int pages = 1)
    {
        var kids = string.Join(" ", Enumerable.Range(0, pages).Select(i => $"{5+i} 0 R"));
        const string text = "BT /F1 16 Tf 40 760 Td (Fictional Knowledge Vine report - Term 4) Tj ET";
        var objects = new List<string> { $"<< /Type /Catalog /Pages 2 0 R {catalogExtra} >>", $"<< /Type /Pages /Kids [{kids}] /Count {pages} >>",
            "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>", $"<< /Length {text.Length} >>\nstream\n{text}\nendstream" };
        for (var i=0;i<pages;i++) objects.Add("<< /Type /Page /Parent 2 0 R /MediaBox [0 0 595 842] /Resources << /Font << /F1 3 0 R >> >> /Contents 4 0 R >>");
        if (extraObject!="") objects.Add(extraObject);
        var data=new StringBuilder("%PDF-1.4\n% Fictional test only\n");var offsets=new List<int>{0};
        for(var i=0;i<objects.Count;i++){offsets.Add(Encoding.ASCII.GetByteCount(data.ToString()));data.Append($"{i+1} 0 obj\n{objects[i]}\nendobj\n");}
        var start=Encoding.ASCII.GetByteCount(data.ToString());data.Append($"xref\n0 {offsets.Count}\n0000000000 65535 f \n");
        foreach(var offset in offsets.Skip(1))data.Append($"{offset:D10} 00000 n \n");
        data.Append($"trailer\n<< /Size {offsets.Count} /Root 1 0 R >>\nstartxref\n{start}\n%%EOF\n");return Encoding.ASCII.GetBytes(data.ToString());
    }
    private static async Task Login(AuthFixture t,PortalUser user){Assert.Equal(HttpStatusCode.OK,(await t.Login(user)).StatusCode);await t.Csrf();}
    private static async Task<Student> Child(AuthFixture t)
    {
        await using var scope=t.Factory.Services.CreateAsyncScope();var db=scope.ServiceProvider.GetRequiredService<PortalDbContext>();
        var child=new Student{FirstName="Avery",LastName="Fictional"};db.Students.Add(child);await db.SaveChangesAsync();
        db.ParentStudents.Add(new(){StudentId=child.Id,ParentUserId=t.Parent.Id,LinkedByUserId=t.Admin.Id});await db.SaveChangesAsync();return child;
    }
    private static void Monday(AuthFixture t)=>t.Factory.Clock.Set(new(2026,11,23,8,0,0,TimeSpan.Zero));
    private static async Task<HttpResponseMessage> Raw(AuthFixture t,Student child,byte[] bytes,Guid? request=null,ReportCardView? previous=null,string filename="report.pdf",string contentType="application/pdf")
    {
        using var form=new MultipartFormDataContent();var file=new ByteArrayContent(bytes);file.Headers.ContentType=new(contentType);form.Add(file,"file",filename);
        form.Add(new StringContent((request??Guid.NewGuid()).ToString()),"requestId");form.Add(new StringContent(child.Id.ToString()),"studentId");
        form.Add(new StringContent("Term 4 report · 2026"),"title");form.Add(new StringContent("2026"),"academicYear");form.Add(new StringContent("4"),"term");
        if(previous!=null){form.Add(new StringContent(previous.Id.ToString()),"replacesReportId");form.Add(new StringContent(previous.Version.ToString()),"expectedReplacedVersion");}
        return await t.Client.PostAsync(Api+"/upload",form);
    }
    private static async Task<ReportCardView> Upload(AuthFixture t,Student child,ReportCardView? previous=null)
    {await Login(t,t.Admin);var r=await Raw(t,child,Pdf(),previous:previous);Assert.True(r.IsSuccessStatusCode,await r.Content.ReadAsStringAsync());return(await r.Content.ReadFromJsonAsync<ReportCardView>())!;}
    private static ReportActionInput Confirm(ReportCardView row,ReportCardView? previous=null)=>new(row.Version,row.StudentId,row.Sha256,previous?.Version);
    private static async Task<ReportCardView> Publish(AuthFixture t,ReportCardView row,ReportCardView? previous=null)
    {await Login(t,t.Admin);var r=await t.Client.PostAsJsonAsync(Api+$"/{row.Id}/publish",Confirm(row,previous));Assert.True(r.IsSuccessStatusCode,await r.Content.ReadAsStringAsync());return(await r.Content.ReadFromJsonAsync<ReportCardView>())!;}

    [Fact] public void PassivePdfParserAcceptsAStandardDocument()
    {
        var file=Path.GetTempFileName();try{File.WriteAllBytes(file,Pdf());Assert.Equal(0,PortalReportStore.ValidateWorker(["--report-validate",file]));}finally{File.Delete(file);}
    }
    [Theory]
    [InlineData("/OpenAction 6 0 R","<< /S /JavaScript /JS (app.alert\\(1\\)) >>")]
    [InlineData("/Names << /J#61vaScript 6 0 R >>","<< /Names [] >>")]
    [InlineData("/AcroForm 6 0 R","<< /Fields [] >>")]
    [InlineData("/Names << /EmbeddedFiles 6 0 R >>","<< /Names [] >>")]
    [InlineData("/OpenAction 6 0 R","<< /S /Launch /F (file) >>")]
    [InlineData("/Names 6 0 R","<< /S /URI /URI (javascript:alert) >>")]
    public void ParserRejectsActiveContentIncludingEscapedPdfNames(string extra,string obj)
    {var file=Path.GetTempFileName();try{File.WriteAllBytes(file,Pdf(extra,obj));Assert.Equal(2,PortalReportStore.ValidateWorker(["--report-validate",file]));}finally{File.Delete(file);}}
    [Theory][InlineData("%PDF-1.4\nThis is not a PDF.\n%%EOF")][InlineData("<html>not a report</html>")]
    public void HeaderOrExtensionCannotMakeMalformedBytesSafe(string content)
    {var file=Path.GetTempFileName();try{File.WriteAllText(file,content);Assert.Equal(2,PortalReportStore.ValidateWorker(["--report-validate",file]));}finally{File.Delete(file);}}
    [Fact] public void ParserRejectsMoreThanFiftyPages()
    {var file=Path.GetTempFileName();try{File.WriteAllBytes(file,Pdf(pages:51));Assert.Equal(2,PortalReportStore.ValidateWorker(["--report-validate",file]));}finally{File.Delete(file);}}
    [Fact] public void EarlierPrivacyNoticeRemainsAvailableUnchanged()
    {Assert.Equal("2026-11-23-v1",PortalLegalDocuments.Privacy.Version);Assert.Contains("30 days",PortalLegalDocuments.Privacy.Markdown);Assert.DoesNotContain("### 17.",PortalLegalDocuments.Find("privacy-2026-10-27-v1")!.Markdown);}
    [Fact] public void ValidPasswordProtectedPdfIsRejected()
    {Assert.Equal(2,PortalReportStore.ValidateWorker(["--report-validate",Path.Combine(AppContext.BaseDirectory,"Fixtures/report-password-protected.pdf")]));}

    [PortalBootstrapFact]public async Task AdminDraftMustBeConfirmedAndPublishesImmediatelyWithThirtyDayWindow()
    {
        await using var t=await AuthFixture.Create();Monday(t);var child=await Child(t);var draft=await Upload(t,child);
        Assert.Equal("draft",draft.Status);Assert.Equal(t.Factory.Clock.GetUtcNow().AddDays(7).UtcDateTime,draft.ExpiresAt);
        await Login(t,t.Parent);Assert.Empty((await t.Client.GetFromJsonAsync<ReportWindow>(Api+"/parent"))!.Reports);
        Assert.Equal(HttpStatusCode.NotFound,(await t.Client.GetAsync(Api+$"/files/{draft.Id}/view")).StatusCode);
        await Login(t,t.Admin);Assert.Equal(HttpStatusCode.BadRequest,(await t.Client.PostAsJsonAsync(Api+$"/{draft.Id}/publish",new ReportActionInput(draft.Version))).StatusCode);
        var report=await Publish(t,draft);Assert.Equal("published",report.Status);Assert.Equal(t.Factory.Clock.GetUtcNow().AddDays(30).UtcDateTime,report.ExpiresAt);
        await Login(t,t.Parent);Assert.Single((await t.Client.GetFromJsonAsync<ReportWindow>(Api+"/parent"))!.Reports);
        foreach(var variant in new[]{"view","download"}){var r=await t.Client.GetAsync(Api+$"/files/{report.Id}/{variant}");Assert.Equal(HttpStatusCode.OK,r.StatusCode);Assert.Equal("application/pdf",r.Content.Headers.ContentType!.MediaType);Assert.True(r.Headers.CacheControl!.NoStore);Assert.Contains("sandbox",r.Headers.GetValues("Content-Security-Policy").Single());Assert.Equal(Pdf(),await r.Content.ReadAsByteArrayAsync());}
        Assert.Contains("attachment",(await t.Client.GetAsync(Api+$"/files/{report.Id}/download")).Content.Headers.ContentDisposition!.ToString());
    }
    [PortalBootstrapFact]public async Task RoleAndCsrfBoundariesProtectReportsAndUploads()
    {
        await using var t=await AuthFixture.Create();Monday(t);var child=await Child(t);
        Assert.Equal(HttpStatusCode.Unauthorized,(await t.Client.GetAsync(Api+"/parent")).StatusCode);
        await Login(t,t.Teacher);Assert.Equal(HttpStatusCode.Forbidden,(await Raw(t,child,Pdf())).StatusCode);Assert.Equal(HttpStatusCode.Forbidden,(await t.Client.GetAsync(Api+"/admin")).StatusCode);
        await Login(t,t.Parent);Assert.Equal(HttpStatusCode.Forbidden,(await Raw(t,child,Pdf())).StatusCode);
        await Login(t,t.Admin);t.Client.DefaultRequestHeaders.Remove("X-XSRF-TOKEN");Assert.Equal(HttpStatusCode.BadRequest,(await Raw(t,child,Pdf())).StatusCode);
    }
    [PortalBootstrapFact]public async Task WrongFamilyUnlinkAndDepartureBlockBothViewsAndRanges()
    {
        await using var t=await AuthFixture.Create();Monday(t);var child=await Child(t);var report=await Publish(t,await Upload(t,child));
        await using(var scope=t.Factory.Services.CreateAsyncScope()){var db=scope.ServiceProvider.GetRequiredService<PortalDbContext>();var link=await db.ParentStudents.SingleAsync(x=>x.StudentId==child.Id);db.ParentStudents.Remove(link);await db.SaveChangesAsync();}
        await Login(t,t.Parent);t.Client.DefaultRequestHeaders.Range=new(0,30);Assert.Equal(HttpStatusCode.NotFound,(await t.Client.GetAsync(Api+$"/files/{report.Id}/view")).StatusCode);Assert.Empty((await t.Client.GetFromJsonAsync<ReportWindow>(Api+"/parent"))!.Reports);t.Client.DefaultRequestHeaders.Range=null;
        await using(var scope=t.Factory.Services.CreateAsyncScope()){var db=scope.ServiceProvider.GetRequiredService<PortalDbContext>();db.ParentStudents.Add(new(){StudentId=child.Id,ParentUserId=t.Parent.Id,LinkedByUserId=t.Admin.Id});var c=await db.Students.SingleAsync(x=>x.Id==child.Id);c.IsActive=false;await db.SaveChangesAsync();}
        Assert.Equal(HttpStatusCode.NotFound,(await t.Client.GetAsync(Api+$"/files/{report.Id}/download")).StatusCode);
    }
    [PortalBootstrapFact]public async Task ExactExpiryBlocksNewRequestsBeforeCleanupAndCleanupReclaimsBytes()
    {
        await using var t=await AuthFixture.Create();Monday(t);var report=await Publish(t,await Upload(t,await Child(t)));
        t.Factory.Clock.Set(new DateTimeOffset(report.ExpiresAt).AddSeconds(-1));await Login(t,t.Parent);
        t.Client.DefaultRequestHeaders.Range=new(0,20);Assert.Equal(HttpStatusCode.PartialContent,(await t.Client.GetAsync(Api+$"/files/{report.Id}/view")).StatusCode);
        t.Factory.Clock.Advance(TimeSpan.FromSeconds(1));foreach(var v in new[]{"view","download"})Assert.Equal(HttpStatusCode.NotFound,(await t.Client.GetAsync(Api+$"/files/{report.Id}/{v}")).StatusCode);
        await using var scope=t.Factory.Services.CreateAsyncScope();var store=scope.ServiceProvider.GetRequiredService<PortalReportStore>();Assert.True(store.Exists(report.Id));
        var cleanup=scope.ServiceProvider.GetRequiredService<PortalReportCleanup>();Assert.Equal(1,await cleanup.Run(default));Assert.False(Directory.Exists(store.DirectoryFor(report.Id)));Assert.Equal(0,await cleanup.Run(default));
        var db=scope.ServiceProvider.GetRequiredService<PortalDbContext>();Assert.NotNull((await db.ReportCards.SingleAsync(r=>r.Id==report.Id)).DeletedAt);Assert.True(await db.ReportCardEvents.AnyAsync(e=>e.ReportCardId==report.Id&&e.Kind=="deleted"));
    }
    [PortalBootstrapFact]public async Task CorrectionPreservesOriginalDeadlineAndBlocksOldUrlsOnlyWhenPublished()
    {
        await using var t=await AuthFixture.Create();Monday(t);var child=await Child(t);var first=await Publish(t,await Upload(t,child));t.Factory.Clock.Advance(TimeSpan.FromDays(3));
        var correction=await Upload(t,child,first);await Login(t,t.Parent);Assert.Equal(first.Id,Assert.Single((await t.Client.GetFromJsonAsync<ReportWindow>(Api+"/parent"))!.Reports).Id);
        var newer=await Publish(t,correction,first);Assert.Equal(first.ExpiresAt,newer.ExpiresAt);Assert.Equal(first.FirstPublishedAt,newer.FirstPublishedAt);
        await Login(t,t.Parent);Assert.Equal(HttpStatusCode.NotFound,(await t.Client.GetAsync(Api+$"/files/{first.Id}/view")).StatusCode);Assert.Equal(newer.Id,Assert.Single((await t.Client.GetFromJsonAsync<ReportWindow>(Api+"/parent"))!.Reports).Id);
        await using var scope=t.Factory.Services.CreateAsyncScope();Assert.Equal(1,await scope.ServiceProvider.GetRequiredService<PortalReportCleanup>().Run(default));Assert.True(scope.ServiceProvider.GetRequiredService<PortalReportStore>().Exists(newer.Id));
    }
    [PortalBootstrapFact]public async Task RetryIsDuplicateSafeAndCannotChangeTheUploadedBytes()
    {
        await using var t=await AuthFixture.Create();Monday(t);var child=await Child(t);await Login(t,t.Admin);var id=Guid.NewGuid();var one=await Raw(t,child,Pdf(),id);Assert.True(one.IsSuccessStatusCode,await one.Content.ReadAsStringAsync());
        var repeat=await Raw(t,child,Pdf(),id);Assert.True(repeat.IsSuccessStatusCode,await repeat.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.Conflict,(await Raw(t,child,Pdf(pages:2),id)).StatusCode);
        var window=await t.Client.GetFromJsonAsync<ReportWindow>(Api+"/admin");Assert.Single(window!.Reports);
    }
    [PortalBootstrapFact]public async Task InvalidPdfTypesAndSizesNeverLeavePublishedOrOrphanFiles()
    {
        await using var t=await AuthFixture.Create();Monday(t);var child=await Child(t);await Login(t,t.Admin);
        Assert.Equal(HttpStatusCode.BadRequest,(await Raw(t,child,Pdf(),filename:"not-pdf.jpg")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,(await Raw(t,child,Encoding.ASCII.GetBytes("%PDF-1.4\nnot a PDF\n%%EOF"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,(await Raw(t,child,Pdf("/OpenAction 6 0 R","<< /S /JavaScript /JS (bad) >>"))).StatusCode);
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge,(await Raw(t,child,new byte[10*1024*1024+1])).StatusCode);
        await using var scope=t.Factory.Services.CreateAsyncScope();Assert.Empty(Directory.EnumerateDirectories(scope.ServiceProvider.GetRequiredService<PortalReportStore>().Root));Assert.Empty(await scope.ServiceProvider.GetRequiredService<PortalDbContext>().ReportCards.ToArrayAsync());
    }
    [PortalBootstrapFact]public async Task StaleReviewMissingFileAndWrongStudentConfirmationCannotPublish()
    {
        await using var t=await AuthFixture.Create();Monday(t);var draft=await Upload(t,await Child(t));
        Assert.Equal(HttpStatusCode.Conflict,(await t.Client.PostAsJsonAsync(Api+$"/{draft.Id}/publish",Confirm(draft)with{ExpectedVersion=99})).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,(await t.Client.PostAsJsonAsync(Api+$"/{draft.Id}/publish",Confirm(draft)with{ConfirmedStudentId=Guid.NewGuid()})).StatusCode);
        await using(var scope=t.Factory.Services.CreateAsyncScope())File.Delete(scope.ServiceProvider.GetRequiredService<PortalReportStore>().FileFor(draft.Id));
        Assert.Equal(HttpStatusCode.Conflict,(await t.Client.PostAsJsonAsync(Api+$"/{draft.Id}/publish",Confirm(draft))).StatusCode);
    }
    [PortalBootstrapFact]public async Task AbandonedDraftExpiresAfterSevenDaysAndMetadataCannotBeRetargetedOrExtended()
    {
        await using var t=await AuthFixture.Create();Monday(t);var draft=await Upload(t,await Child(t));
        await using(var scope=t.Factory.Services.CreateAsyncScope())
        {var db=scope.ServiceProvider.GetRequiredService<PortalDbContext>();var error=await Assert.ThrowsAsync<Npgsql.PostgresException>(()=>db.Database.ExecuteSqlInterpolatedAsync($"UPDATE student_report_cards SET expires_at=expires_at+interval '1 day' WHERE id={draft.Id}"));Assert.Equal("23514",error.SqlState);}
        t.Factory.Clock.Advance(TimeSpan.FromDays(7));await Login(t,t.Admin);Assert.Equal(HttpStatusCode.NotFound,(await t.Client.GetAsync(Api+$"/files/{draft.Id}/view")).StatusCode);
        await using var cleanupScope=t.Factory.Services.CreateAsyncScope();Assert.Equal(1,await cleanupScope.ServiceProvider.GetRequiredService<PortalReportCleanup>().Run(default));
    }
    [PortalBootstrapFact]public async Task WithdrawingAndRenamingRequireCurrentVersionsAndDoNotResetRetention()
    {
        await using var t=await AuthFixture.Create();Monday(t);var draft=await Upload(t,await Child(t));
        var rename=await t.Client.PutAsJsonAsync(Api+$"/{draft.Id}/title",new ReportTitleInput(draft.Version,"A corrected title"));Assert.True(rename.IsSuccessStatusCode,await rename.Content.ReadAsStringAsync());var named=(await rename.Content.ReadFromJsonAsync<ReportCardView>())!;Assert.Equal(draft.ExpiresAt,named.ExpiresAt);Assert.True(named.Version>draft.Version);
        Assert.Equal(HttpStatusCode.Conflict,(await t.Client.PostAsJsonAsync(Api+$"/{draft.Id}/withdraw",new ReportActionInput(draft.Version))).StatusCode);
        var r=await Publish(t,named);Assert.Equal(HttpStatusCode.OK,(await t.Client.PostAsJsonAsync(Api+$"/{r.Id}/withdraw",new ReportActionInput(r.Version))).StatusCode);
        await Login(t,t.Parent);Assert.Equal(HttpStatusCode.NotFound,(await t.Client.GetAsync(Api+$"/files/{r.Id}/download")).StatusCode);
    }
    [PortalBootstrapFact]public async Task ReportCanCrossNewYearWithoutInheritingTheDailyNoteYearFilter()
    {
        await using var t=await AuthFixture.Create();t.Factory.Clock.Set(new(2026,12,23,12,0,0,TimeSpan.Zero));var r=await Publish(t,await Upload(t,await Child(t)));t.Factory.Clock.Set(new(2027,1,2,12,0,0,TimeSpan.Zero));await Login(t,t.Parent);Assert.Equal(r.Id,Assert.Single((await t.Client.GetFromJsonAsync<ReportWindow>(Api+"/parent"))!.Reports).Id);
    }
    [PortalBootstrapFact]public async Task AnotherReadyParentCannotGuessAReportIdOrSeeItsMetadata()
    {
        await using var t=await AuthFixture.Create();Monday(t);var report=await Publish(t,await Upload(t,await Child(t)));var email=Guid.NewGuid().ToString("N")+"@example.test";
        var outsider=new PortalUser{Email=email,UserName=email,FirstName="Other",LastName="Fictional Family",EmailConfirmed=true,IsActive=true};
        await using(var scope=t.Factory.Services.CreateAsyncScope()){var users=scope.ServiceProvider.GetRequiredService<Microsoft.AspNetCore.Identity.UserManager<PortalUser>>();Assert.True((await users.CreateAsync(outsider,"Fictional-Password-42!")).Succeeded);Assert.True((await users.AddToRoleAsync(outsider,"Parent")).Succeeded);}
        Assert.Equal(HttpStatusCode.OK,(await t.Login(outsider,"Fictional-Password-42!")).StatusCode);
        Assert.Empty((await t.Client.GetFromJsonAsync<ReportWindow>(Api+"/parent"))!.Reports);Assert.Equal(HttpStatusCode.NotFound,(await t.Client.GetAsync(Api+$"/files/{report.Id}/download")).StatusCode);
    }
    private sealed class FailingStore(Microsoft.Extensions.Configuration.IConfiguration config,Microsoft.Extensions.Hosting.IHostEnvironment env):PortalReportStore(config,env)
    {public override void Delete(Guid id)=>throw new IOException("Synthetic failure");}
    [PortalBootstrapFact]public async Task CleanupRetriesAfterFailureAndRetainsOnlyMinimalAuditMetadata()
    {
        await using var t=await AuthFixture.Create();Monday(t);var report=await Publish(t,await Upload(t,await Child(t)));t.Factory.Clock.Set(new DateTimeOffset(report.ExpiresAt));
        await using(var scope=t.Factory.Services.CreateAsyncScope()){
            var db=scope.ServiceProvider.GetRequiredService<PortalDbContext>();var bad=new FailingStore(scope.ServiceProvider.GetRequiredService<Microsoft.Extensions.Configuration.IConfiguration>(),scope.ServiceProvider.GetRequiredService<Microsoft.Extensions.Hosting.IHostEnvironment>());
            Assert.Equal(0,await new PortalReportCleanup(db,bad,t.Factory.Clock).Run(default));var row=await db.ReportCards.SingleAsync(r=>r.Id==report.Id);Assert.Null(row.DeletedAt);Assert.Contains("retry",row.CleanupError);Assert.True(bad.Exists(row.Id));
        }
        await using(var scope=t.Factory.Services.CreateAsyncScope()){
            Assert.Equal(1,await scope.ServiceProvider.GetRequiredService<PortalReportCleanup>().Run(default));var db=scope.ServiceProvider.GetRequiredService<PortalDbContext>();Assert.True(await db.ReportCardEvents.AnyAsync(e=>e.Kind=="cleanup_failed"&&e.ReportCardId==report.Id));Assert.True(await db.ReportCardEvents.AnyAsync(e=>e.Kind=="deleted"&&e.ReportCardId==report.Id));
        }
    }
    [PortalBootstrapFact]public async Task LateReplacementCannotExtendOrReopenAnExpiredReportPeriod()
    {
        await using var t=await AuthFixture.Create();Monday(t);var child=await Child(t);var report=await Publish(t,await Upload(t,child));t.Factory.Clock.Set(new DateTimeOffset(report.ExpiresAt));
        await Login(t,t.Admin);Assert.Equal(HttpStatusCode.Conflict,(await Raw(t,child,Pdf(),previous:report)).StatusCode);Assert.Equal(HttpStatusCode.Conflict,(await Raw(t,child,Pdf())).StatusCode);
    }
    [PortalPostgresFact]public async Task RuntimeCannotDeleteReportMetadataOrRewriteAuditEvents()
    {
        await using var t=await PortalPostgresFixture.Create();
        Assert.False(await t.Scalar<bool>("SELECT has_table_privilege(current_user,'public.student_report_cards','DELETE')"));
        Assert.False(await t.Scalar<bool>("SELECT has_table_privilege(current_user,'public.student_report_card_events','UPDATE')"));
        Assert.False(await t.Scalar<bool>("SELECT has_table_privilege(current_user,'public.student_report_card_events','DELETE')"));
    }
}
