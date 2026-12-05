using System.Net;
using System.Net.Http.Json;
using KnowledgeVineAPI.Data;
using KnowledgeVineAPI.Models.Portal;
using KnowledgeVineAPI.Services.Portal;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using static KnowledgeVineAPI.Tests.PortalAuthHttpTests;

namespace KnowledgeVineAPI.Tests;
public class PortalNoteApprovalTests
{
    private static string Editor(Guid student)=>$"/portal/teacher/students/{student}/note";
    private static string Feed(Guid student)=>$"/portal/parent/children/{student}/updates";
    private static string Review(Guid note)=>$"/portal/admin/daily-notes/{note}";
    private static void At(AuthFixture t,int hour,int minute=0,int days=0){var now=t.Factory.Clock.GetUtcNow().AddDays(days);t.Factory.Clock.Set(new(now.Year,now.Month,now.Day,hour,minute,0,TimeSpan.Zero));}
    private static async Task Login(AuthFixture t,PortalUser user){Assert.Equal(HttpStatusCode.OK,(await t.Login(user)).StatusCode);await t.Csrf();}
    private static async Task<Student> Child(AuthFixture t){
        await using var scope=t.Factory.Services.CreateAsyncScope();var db=scope.ServiceProvider.GetRequiredService<PortalDbContext>();
        var s=new Student{FirstName="Fictional",LastName="Review",Teachers=[new(){TeacherUserId=t.Teacher.Id}]};db.Students.Add(s);
        db.ParentStudents.Add(new(){StudentId=s.Id,ParentUserId=t.Parent.Id,LinkedByUserId=t.Admin.Id});await db.SaveChangesAsync();return s;
    }
    private static DailyCareDetails Care()=>new(){Potty=["dry","toilet"],ChangesVisits=3,PottyNotes="Independent hand washing.",Breakfast="all",Snack="some",Lunch="all",Moods=["happy","other"],MoodOther="Excited about counting.",Nap="slept",NapStart="12:10",NapEnd="13:00"};
    private static async Task<TeacherNote> Save(AuthFixture t,Student child,string text="A fictional discovery.",bool submit=true,int? version=null,DailyCareDetails? care=null,DateOnly? date=null){
        await Login(t,t.Teacher);var r=await t.Client.PutAsJsonAsync(Editor(child.Id),new SaveTeacherNoteRequest(date??PortalSchoolTime.Date(t.Factory.Clock.GetUtcNow()),text,submit,version,care));
        Assert.True(r.StatusCode==HttpStatusCode.OK,await r.Content.ReadAsStringAsync());return (await r.Content.ReadFromJsonAsync<TeacherEditor>())!.Note!;
    }
    private static async Task<TeacherEditor> Draft(AuthFixture t,Student child,string text,int? noteVersion,DailyCareDetails? care=null){
        await Login(t,t.Teacher);var r=await t.Client.PutAsJsonAsync($"/portal/teacher/students/{child.Id}/draft",new SaveWorkingCopyRequest(PortalSchoolTime.Date(t.Factory.Clock.GetUtcNow()),text,care??new(),Guid.NewGuid(),0,noteVersion));Assert.True(r.IsSuccessStatusCode,await r.Content.ReadAsStringAsync());return (await r.Content.ReadFromJsonAsync<TeacherEditor>())!;
    }
    private static async Task<TeacherNote> SubmitDraft(AuthFixture t,Student child,TeacherEditor draft){
        await Login(t,t.Teacher);var r=await t.Client.PostAsJsonAsync($"/portal/teacher/students/{child.Id}/draft/submit",new WorkingCopyAction(draft.Date,Guid.NewGuid(),draft.DraftVersion,draft.Note?.Version));Assert.True(r.IsSuccessStatusCode,await r.Content.ReadAsStringAsync());return (await r.Content.ReadFromJsonAsync<TeacherEditor>())!.Note!;
    }
    private static async Task<AdminNoteReview> Detail(AuthFixture t,Guid note){await Login(t,t.Admin);return (await t.Client.GetFromJsonAsync<AdminNoteReview>(Review(note)))!;}
    private static async Task<AdminNoteReview> Decide(AuthFixture t,AdminNoteReview data,string decision="approved",string feedback=""){
        await Login(t,t.Admin);var r=await t.Client.PostAsJsonAsync(Review(data.Id)+"/review",Input(data,decision,feedback));
        Assert.True(r.StatusCode==HttpStatusCode.OK,await r.Content.ReadAsStringAsync());return (await r.Content.ReadFromJsonAsync<AdminNoteReview>())!;
    }
    private static ReviewNoteRequest Input(AdminNoteReview d,string decision="approved",string feedback="")=>new(d.Submission!.Id,d.NoteVersion,d.Submission.Version,decision,feedback);
    private static async Task<ParentFeed> Parent(AuthFixture t,Guid student){
        // Also use the service directly so a failed query reports its actual diagnostic.
        await using var scope=t.Factory.Services.CreateAsyncScope();return await scope.ServiceProvider.GetRequiredService<PortalParentService>().FeedAsync(t.Parent.Id,student,null,20,null,default);
    }
    private static async Task<long> SqlCount(AuthFixture t,Guid student){await using var scope=t.Factory.Services.CreateAsyncScope();var db=scope.ServiceProvider.GetRequiredService<PortalDbContext>();await using var cmd=new NpgsqlCommand("SELECT count(*) FROM pg_temp.portal_parent_updates(@parent,@child)",(NpgsqlConnection)db.Database.GetDbConnection());cmd.Parameters.AddWithValue("parent",t.Parent.Id);cmd.Parameters.AddWithValue("child",student);return (long)(await cmd.ExecuteScalarAsync())!;}
    [PortalBootstrapFact] public async Task UnapprovedContentIsHiddenAfter1600InFeedDirectRouteAndSql(){
        await using var t=await AuthFixture.Create();At(t,15);var child=await Child(t);var n=await Save(t,child,care:Care());
        Assert.False(n.IsReleased);Assert.Equal("awaiting_review",n.ReviewStatus);Assert.Empty((await Parent(t,child.Id)).Notes);Assert.Equal(0,await SqlCount(t,child.Id));
        await Login(t,t.Parent);Assert.Equal(HttpStatusCode.NotFound,(await t.Client.GetAsync(Feed(child.Id)+"/"+n.Id)).StatusCode);
    }
    [PortalBootstrapFact] public async Task ApprovalBefore1600PublishesCompleteSnapshotAtExactBoundary(){
        await using var t=await AuthFixture.Create();At(t,12,30);var child=await Child(t);var n=await Save(t,child,care:Care());
        var d=await Detail(t,n.Id);Assert.True(d.CanReview);Assert.Equal("all",d.Submission!.Care.Lunch);var approved=await Decide(t,d);Assert.Equal("approved",approved.Status);
        Assert.Empty((await Parent(t,child.Id)).Notes);At(t,14);var visible=Assert.Single((await Parent(t,child.Id)).Notes);
        Assert.Equal(n.NoteText,visible.NoteText);Assert.Equal(Care().Potty,visible.Care!.Potty);Assert.Equal(Care().MoodOther,visible.Care.MoodOther);Assert.Equal("13:00",visible.Care.NapEnd);Assert.Equal(1,await SqlCount(t,child.Id));
        await Login(t,t.Parent);var response=await t.Client.GetAsync(Feed(child.Id)+"/"+n.Id);Assert.Equal(HttpStatusCode.OK,response.StatusCode);Assert.True(response.Headers.CacheControl?.NoStore);
        var body=await response.Content.ReadAsStringAsync();Assert.DoesNotContain("feedback",body);Assert.DoesNotContain("reviewedBy",body);
    }
    [PortalBootstrapFact] public async Task LateApprovalAndNextMorningBackdateDoNotWaitForAnother1600(){
        await using var t=await AuthFixture.Create();At(t,12);var child=await Child(t);var n=await Save(t,child,date:PortalSchoolTime.Date(t.Factory.Clock.GetUtcNow()).AddDays(-1));
        At(t,14,20);Assert.Empty((await Parent(t,child.Id)).Notes);var approved=await Decide(t,await Detail(t,n.Id));Assert.Equal("released",approved.Status);Assert.Single((await Parent(t,child.Id)).Notes);
        At(t,8,0,1);var yesterday=await Child(t);var second=await Save(t,yesterday,date:PortalSchoolTime.Date(t.Factory.Clock.GetUtcNow()).AddDays(-1));
        At(t,7,0,1);await Decide(t,await Detail(t,second.Id));Assert.Single((await Parent(t,yesterday.Id)).Notes);
    }
    [PortalBootstrapFact] public async Task RequestChangesKeepsPrivateFeedbackAndResubmissionGetsNewReview(){
        await using var t=await AuthFixture.Create();At(t,15);var child=await Child(t);var n=await Save(t,child);var detail=await Detail(t,n.Id);
        var invalid=await t.Client.PostAsJsonAsync(Review(n.Id)+"/review",Input(detail,"changes_requested"," "));Assert.Equal(HttpStatusCode.BadRequest,invalid.StatusCode);
        var returned=await Decide(t,detail,"changes_requested","Please check the lunch selection.");Assert.Equal("changes_requested",returned.Status);Assert.Empty((await Parent(t,child.Id)).Notes);
        await Login(t,t.Teacher);var editor=(await t.Client.GetFromJsonAsync<TeacherEditor>(Editor(child.Id)))!;Assert.Contains("lunch",editor.Note!.ReviewFeedback);
        var corrected=await Save(t,child,"Lunch checked.",true,n.Version,Care());var fresh=await Detail(t,n.Id);Assert.NotEqual(detail.Submission!.Id,fresh.Submission!.Id);Assert.Equal(2,fresh.History.Length);Assert.Equal("pending",fresh.Submission.Decision);
        await Decide(t,fresh);Assert.Equal("Lunch checked.",Assert.Single((await Parent(t,child.Id)).Notes).NoteText);Assert.Empty(t.Factory.Mail.Messages);
    }
    [PortalBootstrapFact] public async Task AutosaveBeforeFirstReleasePreservesApprovalButExplicitResubmissionRequiresReview(){
        await using var t=await AuthFixture.Create();At(t,12);var child=await Child(t);var n=await Save(t,child);var d=await Detail(t,n.Id);await Decide(t,d);
        At(t,13);var changed=await Draft(t,child,"Changed but not submitted.",n.Version);Assert.Equal("approved",(await Detail(t,n.Id)).Status);Assert.Empty((await Parent(t,child.Id)).Notes);
        var resubmitted=await SubmitDraft(t,child,changed);At(t,14);Assert.Empty((await Parent(t,child.Id)).Notes);Assert.Equal(0,await SqlCount(t,child.Id));
        await Login(t,t.Admin);Assert.Equal(HttpStatusCode.Conflict,(await t.Client.PostAsJsonAsync(Review(n.Id)+"/review",Input(d))).StatusCode);
        await Decide(t,await Detail(t,n.Id));Assert.Equal(changed.WorkingCopy!.NoteText,Assert.Single((await Parent(t,child.Id)).Notes).NoteText);
    }
    [PortalBootstrapFact] public async Task ReleasedSnapshotRemainsUntilCorrectionApprovalIncludingAllCareAndMetadata(){
        await using var t=await AuthFixture.Create();At(t,15);var child=await Child(t);var n=await Save(t,child,care:Care());await Decide(t,await Detail(t,n.Id));var original=Assert.Single((await Parent(t,child.Id)).Notes);
        t.Factory.Clock.Advance(TimeSpan.FromMinutes(1));var changed=await Draft(t,child,"Unreviewed correction.",n.Version,new(){Lunch="little_none"});
        var before=Assert.Single((await Parent(t,child.Id)).Notes);Assert.Equal(original.NoteText,before.NoteText);Assert.Equal("all",before.Care!.Lunch);Assert.Equal(original.UpdatedAt,before.UpdatedAt);
        var submitted=await SubmitDraft(t,child,changed);Assert.True(submitted.IsReleased);Assert.Equal(original.NoteText,Assert.Single((await Parent(t,child.Id)).Notes).NoteText);
        await Decide(t,await Detail(t,n.Id));var after=Assert.Single((await Parent(t,child.Id)).Notes);Assert.Equal(changed.WorkingCopy!.NoteText,after.NoteText);Assert.Equal("little_none",after.Care!.Lunch);Assert.True(after.IsEdited);Assert.Equal(n.Id,after.Id);Assert.Equal(original.SharedAt,after.SharedAt);
    }
    [PortalBootstrapFact] public async Task ExactRevisionAndSingleDecisionRejectStaleAndDuplicateAdminActions(){
        await using var t=await AuthFixture.Create();var child=await Child(t);var n=await Save(t,child);var old=await Detail(t,n.Id);
        await Save(t,child,"A newer submission.",true,n.Version);await Login(t,t.Admin);Assert.Equal(HttpStatusCode.Conflict,(await t.Client.PostAsJsonAsync(Review(n.Id)+"/review",Input(old))).StatusCode);
        var current=await Detail(t,n.Id);await Decide(t,current);Assert.Equal(HttpStatusCode.Conflict,(await t.Client.PostAsJsonAsync(Review(n.Id)+"/review",Input(current,"changes_requested","Too late"))).StatusCode);
    }
    [PortalBootstrapFact] public async Task ReviewEndpointsRequireAdminCsrfAndCurrentEnrollment(){
        await using var t=await AuthFixture.Create();var child=await Child(t);var n=await Save(t,child);var d=await Detail(t,n.Id);
        foreach(var user in new[]{t.Parent,t.Teacher}){await Login(t,user);Assert.Equal(HttpStatusCode.Forbidden,(await t.Client.GetAsync(Review(n.Id))).StatusCode);Assert.Equal(HttpStatusCode.Forbidden,(await t.Client.PostAsJsonAsync(Review(n.Id)+"/review",Input(d))).StatusCode);}
        await Login(t,t.Admin);t.Client.DefaultRequestHeaders.Remove("X-XSRF-TOKEN");Assert.Equal(HttpStatusCode.BadRequest,(await t.Client.PostAsJsonAsync(Review(n.Id)+"/review",Input(d))).StatusCode);
        await t.Csrf();await using(var scope=t.Factory.Services.CreateAsyncScope()){var db=scope.ServiceProvider.GetRequiredService<PortalDbContext>();(await db.Students.FindAsync(child.Id))!.IsActive=false;await db.SaveChangesAsync();}
        Assert.Equal(HttpStatusCode.Conflict,(await t.Client.PostAsJsonAsync(Review(n.Id)+"/review",Input(d))).StatusCode);
    }
    [PortalBootstrapFact] public async Task LegacyPublicationPreservesContentAndEditedMetadataWithoutInventingAReview(){
        await using var t=await AuthFixture.Create();At(t,15);var child=await Child(t);var n=await Save(t,child,care:Care());
        t.Factory.Clock.Advance(TimeSpan.FromMinutes(5));var changed=await Save(t,child,"Previously published correction.",true,n.Version,Care());
        // Model the migration's baseline insert only inside this fixture's session-local tables.
        await using(var scope=t.Factory.Services.CreateAsyncScope()){
            var db=scope.ServiceProvider.GetRequiredService<PortalDbContext>();
            await using var cmd=new NpgsqlCommand("""
                BEGIN;
                ALTER TABLE pg_temp.daily_update_revisions DISABLE TRIGGER check_review;
                DELETE FROM pg_temp.daily_update_revisions WHERE daily_update_id=@note;
                INSERT INTO pg_temp.daily_update_revisions(id,daily_update_id,source_version,publication_epoch,content_json,submitted_by_user_id,submitted_at,earliest_release_at,decision,release_at,feedback,version,is_baseline)
                SELECT gen_random_uuid(),id,version,publication_epoch,to_jsonb(n),updated_by_user_id,updated_at,release_at,'legacy',release_at,'',1,true FROM pg_temp.daily_updates n WHERE id=@note;
                ALTER TABLE pg_temp.daily_update_revisions ENABLE TRIGGER check_review;
                COMMIT;
                """,(NpgsqlConnection)db.Database.GetDbConnection());cmd.Parameters.AddWithValue("note",n.Id);await cmd.ExecuteNonQueryAsync();
        }
        var visible=Assert.Single((await Parent(t,child.Id)).Notes);Assert.Equal(changed.NoteText,visible.NoteText);Assert.Equal(changed.UpdatedAt,visible.UpdatedAt);Assert.True(visible.IsEdited);Assert.Equal(1,await SqlCount(t,child.Id));
        var review=await Detail(t,n.Id);Assert.False(review.CanReview);Assert.Equal("legacy",review.Submission!.Decision);Assert.Null(review.Submission.ReviewedAt);Assert.Null(review.Submission.ReviewedByName);
    }

}

public class PortalNoteApprovalDatabaseTests
{
    [PortalPostgresFact] public async Task SnapshotsCannotBeForgedChangedDeletedOrApprovedByATeacher(){
        await using var db=await PortalPostgresFixture.Create();await db.SaveNote(db.Child.Id,"Immutable submission.",share:true);
        var id=await db.Scalar<Guid>("SELECT r.id FROM daily_update_revisions r JOIN daily_updates n ON n.id=r.daily_update_id WHERE n.student_id=@child",("child",db.Child.Id));
        await db.ExpectFailure("23514",()=>db.Execute("UPDATE daily_update_revisions SET content_json='{}'::jsonb WHERE id=@id",("id",id)));
        await db.ExpectFailure("23514",()=>db.Execute("DELETE FROM daily_update_revisions WHERE id=@id",("id",id)));
        await db.ExpectFailure("42501",()=>db.Execute("UPDATE daily_update_revisions SET decision='approved',reviewed_by_user_id=@teacher WHERE id=@id",("id",id),("teacher",db.Teacher.Id)));
        await db.ExpectFailure("42501",()=>db.Execute("INSERT INTO daily_update_revisions SELECT gen_random_uuid(),daily_update_id,source_version+10,publication_epoch,content_json,submitted_by_user_id,submitted_at,earliest_release_at,decision,reviewed_by_user_id,reviewed_at,release_at,feedback,version,is_baseline FROM daily_update_revisions WHERE id=@id",("id",id)));
        Assert.Equal(0,await db.FeedCount(db.Parent.Id));await db.ApproveSubmissions();
        await db.ExpectFailure("40001",()=>db.Execute("UPDATE daily_update_revisions SET decision='changes_requested',feedback='A duplicate decision',reviewed_by_user_id=@admin WHERE id=@id",("id",id),("admin",db.Admin.Id)));
    }
    [PortalPostgresFact] public async Task AReplacedSubmissionCannotBeApprovedThroughDirectSql(){
        await using var db=await PortalPostgresFixture.Create();await db.SaveNote(db.Child.Id,"Old submission.",share:true);
        var id=await db.Scalar<Guid>("SELECT r.id FROM daily_update_revisions r JOIN daily_updates n ON n.id=r.daily_update_id WHERE n.student_id=@child",("child",db.Child.Id));
        await db.SaveNote(db.Child.Id,"New draft.",version:1);
        await db.ExpectFailure("40001",()=>db.Execute("UPDATE daily_update_revisions SET decision='approved',reviewed_by_user_id=@admin WHERE id=@id",("id",id),("admin",db.Admin.Id)));
        Assert.Equal(0,await db.FeedCount(db.Parent.Id));
    }
}
