using System.Net;
using System.Net.Http.Json;
using KnowledgeVineAPI.Data;
using KnowledgeVineAPI.Models.Portal;
using KnowledgeVineAPI.Services.Portal;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static KnowledgeVineAPI.Tests.PortalAuthHttpTests;

namespace KnowledgeVineAPI.Tests;

public class PortalWorkingCopyTests
{
    private static DateOnly Today(AuthFixture f)=>PortalSchoolTime.Date(f.Factory.Clock.GetUtcNow());
    private static string Url(Guid child)=>$"/portal/teacher/students/{child}/draft";
    private static async Task<Student> Child(AuthFixture f){await using var scope=f.Factory.Services.CreateAsyncScope();var db=scope.ServiceProvider.GetRequiredService<PortalDbContext>();var child=new Student{FirstName="Draft",LastName="Fictional",Teachers=[new(){TeacherUserId=f.Teacher.Id}]};db.Students.Add(child);await db.SaveChangesAsync();return child;}
    private static async Task SignIn(AuthFixture f){Assert.Equal(HttpStatusCode.OK,(await f.Login(f.Teacher)).StatusCode);await f.Csrf();}
    private static SaveWorkingCopyRequest Input(AuthFixture f,int draft=0,int? note=null,string text="A little discovery.")=>new(Today(f),text,new(){Lunch="some",Moods=["happy"]},Guid.NewGuid(),draft,note);
    private static async Task<TeacherEditor> Save(AuthFixture f,Guid child,SaveWorkingCopyRequest input){var response=await f.Client.PutAsJsonAsync(Url(child),input);Assert.True(response.IsSuccessStatusCode,await response.Content.ReadAsStringAsync());Assert.True(response.Headers.CacheControl?.NoStore);return (await response.Content.ReadFromJsonAsync<TeacherEditor>())!;}
    private static WorkingCopyAction Action(AuthFixture f,TeacherEditor editor)=>new(Today(f),Guid.NewGuid(),editor.DraftVersion,editor.Note?.Version);

    [PortalBootstrapFact]
    public async Task AutosavePersistsSharedWorkingCopyWithoutCreatingSubmissionAndRetriesAreIdempotent(){
        await using var f=await AuthFixture.Create();var child=await Child(f);await SignIn(f);var input=Input(f);
        var first=await Save(f,child.Id,input);Assert.Null(first.Note);Assert.Equal("some",first.WorkingCopy!.Care.Lunch);Assert.Equal(1,first.DraftVersion);
        var repeat=await Save(f,child.Id,input);Assert.Equal(first.DraftVersion,repeat.DraftVersion);Assert.Equal(first.WorkingCopy.SavedAt,repeat.WorkingCopy!.SavedAt);
        var reopened=await f.Client.GetFromJsonAsync<TeacherEditor>($"/portal/teacher/students/{child.Id}/note");Assert.Equal(input.NoteText,reopened!.WorkingCopy!.NoteText);
        var list=await f.Client.GetFromJsonAsync<TeacherWorklist>("/portal/teacher/students");Assert.True(Assert.Single(list!.Students).HasWorkingCopy);Assert.Equal("draft",list.Students[0].Status);
        await using var scope=f.Factory.Services.CreateAsyncScope();var db=scope.ServiceProvider.GetRequiredService<PortalDbContext>();Assert.Empty(await db.DailyUpdates.ToArrayAsync());Assert.Empty(await db.DailyUpdateRevisions.ToArrayAsync());Assert.Empty(f.Factory.Mail.Messages);
    }

    [PortalBootstrapFact]
    public async Task SubmissionConsumesDraftAtomicallyAndLostResponseRetryDoesNotSubmitTwice(){
        await using var f=await AuthFixture.Create();var child=await Child(f);await SignIn(f);var saved=await Save(f,child.Id,Input(f));var action=Action(f,saved);
        var response=await f.Client.PostAsJsonAsync(Url(child.Id)+"/submit",action);Assert.Equal(HttpStatusCode.OK,response.StatusCode);var result=(await response.Content.ReadFromJsonAsync<TeacherEditor>())!;
        Assert.Null(result.WorkingCopy);Assert.Equal("shared",result.Note!.Status);Assert.Equal("awaiting_review",result.Note.ReviewStatus);Assert.True(result.DraftVersion>saved.DraftVersion);
        var repeat=await f.Client.PostAsJsonAsync(Url(child.Id)+"/submit",action);Assert.Equal(HttpStatusCode.OK,repeat.StatusCode);Assert.Equal(result.Note.Version,(await repeat.Content.ReadFromJsonAsync<TeacherEditor>())!.Note!.Version);
        Assert.Equal(HttpStatusCode.Conflict,(await f.Client.PutAsJsonAsync(Url(child.Id),Input(f))).StatusCode);
        await using var scope=f.Factory.Services.CreateAsyncScope();var db=scope.ServiceProvider.GetRequiredService<PortalDbContext>();Assert.Single(await db.DailyUpdateRevisions.ToArrayAsync());var row=await db.WorkingCopies.SingleAsync();Assert.Equal("",row.NoteText);Assert.Equal("{}",row.CareJson);
    }

    [PortalBootstrapFact]
    public async Task CorrectionAutosaveKeepsExactPendingAndApprovedSubmissionUnchanged(){
        await using var f=await AuthFixture.Create();var child=await Child(f);await SignIn(f);var saved=await Save(f,child.Id,Input(f));
        var submitted=await f.Client.PostAsJsonAsync(Url(child.Id)+"/submit",Action(f,saved));var original=(await submitted.Content.ReadFromJsonAsync<TeacherEditor>())!;
        await using var scope=f.Factory.Services.CreateAsyncScope();var db=scope.ServiceProvider.GetRequiredService<PortalDbContext>();var revision=await db.DailyUpdateRevisions.SingleAsync();
        var snapshot=revision.ContentJson;var reviewed=await scope.ServiceProvider.GetRequiredService<PortalNoteReviewService>().ReviewAsync(f.Admin.Id,original.Note!.Id,new(revision.Id,original.Note.Version,revision.Version,"approved"),default);
        var approved=await db.DailyUpdateRevisions.AsNoTracking().SingleAsync();var before=System.Text.Json.JsonSerializer.Serialize(approved);
        var correction=await Save(f,child.Id,Input(f,original.DraftVersion,original.Note.Version,"A private correction."));
        Assert.Equal("A private correction.",correction.WorkingCopy!.NoteText);Assert.Equal(original.Note.NoteText,correction.Note!.NoteText);Assert.Equal(original.Note.Version,correction.Note.Version);
        Assert.Equal(before,System.Text.Json.JsonSerializer.Serialize(await db.DailyUpdateRevisions.AsNoTracking().SingleAsync()));Assert.Equal(snapshot,(await db.DailyUpdateRevisions.AsNoTracking().SingleAsync()).ContentJson);
        Assert.Equal(HttpStatusCode.Conflict,(await f.Client.PutAsJsonAsync($"/portal/teacher/students/{child.Id}/note",new SaveTeacherNoteRequest(Today(f),"Old client overwrite",true,original.Note.Version))).StatusCode);
    }

    [PortalBootstrapFact]
    public async Task StaleConflictingAndReusedRequestIdsCannotOverwriteWork(){
        await using var f=await AuthFixture.Create();var child=await Child(f);await SignIn(f);var input=Input(f);var first=await Save(f,child.Id,input);
        Assert.Equal(HttpStatusCode.Conflict,(await f.Client.PutAsJsonAsync(Url(child.Id),input with {NoteText="Different content with same request id"})).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict,(await f.Client.PutAsJsonAsync(Url(child.Id),Input(f))).StatusCode);
        var newer=await Save(f,child.Id,Input(f,first.DraftVersion,text:"Newer copy"));
        Assert.Equal(HttpStatusCode.Conflict,(await f.Client.PostAsJsonAsync(Url(child.Id)+"/submit",Action(f,first))).StatusCode);Assert.Equal("Newer copy",newer.WorkingCopy!.NoteText);
    }

    [PortalBootstrapFact]
    public async Task DiscardRetainsGenerationAndRejectsDelayedRecreation(){
        await using var f=await AuthFixture.Create();var child=await Child(f);await SignIn(f);var first=await Save(f,child.Id,Input(f));
        var result=await f.Client.PostAsJsonAsync(Url(child.Id)+"/discard",Action(f,first));Assert.Equal(HttpStatusCode.OK,result.StatusCode);var discarded=(await result.Content.ReadFromJsonAsync<TeacherEditor>())!;Assert.Null(discarded.WorkingCopy);Assert.Null(discarded.Note);
        Assert.Equal(HttpStatusCode.Conflict,(await f.Client.PutAsJsonAsync(Url(child.Id),Input(f))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict,(await f.Client.PutAsJsonAsync(Url(child.Id),Input(f,first.DraftVersion))).StatusCode);
        Assert.NotNull((await Save(f,child.Id,Input(f,discarded.DraftVersion))).WorkingCopy);
    }

    [PortalBootstrapFact]
    public async Task DraftRoutesEnforceRoleCsrfAssignmentVersionsAndValidation(){
        await using var f=await AuthFixture.Create();var child=await Child(f);
        Assert.Equal(HttpStatusCode.Unauthorized,(await f.Client.PutAsJsonAsync(Url(child.Id),Input(f))).StatusCode);
        foreach(var user in new[]{f.Admin,f.Parent}){await f.Login(user);await f.Csrf();Assert.Equal(HttpStatusCode.Forbidden,(await f.Client.PutAsJsonAsync(Url(child.Id),Input(f))).StatusCode);await f.SignOut();}
        await SignIn(f);f.Client.DefaultRequestHeaders.Remove("X-XSRF-TOKEN");Assert.Equal(HttpStatusCode.BadRequest,(await f.Client.PutAsJsonAsync(Url(child.Id),Input(f))).StatusCode);await f.Csrf();
        foreach(var input in new[]{Input(f) with{RequestId=Guid.Empty},Input(f) with{UpdateDate=null},Input(f) with{UpdateDate=Today(f).AddDays(1)},Input(f) with{ExpectedDraftVersion=null},Input(f) with{Care=new(){Lunch="bad"}},Input(f) with{NoteText=new string('x',2001)}})
            Assert.Equal(HttpStatusCode.BadRequest,(await f.Client.PutAsJsonAsync(Url(child.Id),input)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,(await f.Client.PutAsJsonAsync(Url(Guid.NewGuid()),Input(f))).StatusCode);
        var incomplete=await Save(f,child.Id,Input(f) with{Care=new(){Nap="slept",NapStart="12:00"}});
        Assert.Equal(HttpStatusCode.BadRequest,(await f.Client.PostAsJsonAsync(Url(child.Id)+"/submit",Action(f,incomplete))).StatusCode);
    }
}
