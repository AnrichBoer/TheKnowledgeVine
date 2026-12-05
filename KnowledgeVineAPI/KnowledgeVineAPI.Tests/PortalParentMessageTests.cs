using System.Net;
using System.Net.Http.Json;
using KnowledgeVineAPI.Data;
using KnowledgeVineAPI.Models.Portal;
using KnowledgeVineAPI.Services.Portal;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using static KnowledgeVineAPI.Tests.PortalAuthHttpTests;

namespace KnowledgeVineAPI.Tests;
public class PortalParentMessageTests
{
    private static string ParentPath(Guid child)=>$"/portal/parent/children/{child}/parent-notes";
    private const string TeacherPath="/portal/teacher/parent-notes";
    private const string AdminPath="/portal/admin/parent-notes";
    private static async Task Login(AuthFixture t,PortalUser user){Assert.Equal(HttpStatusCode.OK,(await t.Login(user)).StatusCode);await t.Csrf();}
    private static async Task<Student> Child(AuthFixture t,bool secondTeacher=false){
        await using var scope=t.Factory.Services.CreateAsyncScope();var db=scope.ServiceProvider.GetRequiredService<PortalDbContext>();
        var s=new Student {FirstName="Ava",LastName="Fictional",Teachers=[new() {TeacherUserId=t.Teacher.Id}]};
        if(secondTeacher)s.Teachers.Add(new() {TeacherUserId=t.Admin.Id});
        db.Students.Add(s);await db.SaveChangesAsync();
        db.ParentStudents.Add(new() {ParentUserId=t.Parent.Id,StudentId=s.Id,LinkedByUserId=t.Admin.Id});await db.SaveChangesAsync();return s;
    }
    private static SendParentMessageRequest Input(AuthFixture t,string message="Please send her sunhat home.")=>new(Guid.NewGuid(),message,PortalSchoolTime.ParentNoteTarget(t.Factory.Clock.GetUtcNow()));
    private static async Task<ParentMessageView> Send(AuthFixture t,Guid child,SendParentMessageRequest? input=null){
        var response=await t.Client.PostAsJsonAsync(ParentPath(child),input??Input(t));
        Assert.True(response.StatusCode==HttpStatusCode.OK,await response.Content.ReadAsStringAsync());return (await response.Content.ReadFromJsonAsync<ParentMessageView>())!;
    }
    private static async Task Due(AuthFixture t,PortalUser user){t.Factory.Clock.Set(new(2026,10,22,22,0,0,TimeSpan.Zero));await Login(t,user);}
    private static async Task<PortalUser> User(AuthFixture t,string role){
        await using var scope=t.Factory.Services.CreateAsyncScope();var users=scope.ServiceProvider.GetRequiredService<UserManager<PortalUser>>();
        var email=Guid.NewGuid()+"@example.test";var u=new PortalUser {FirstName="Other",LastName=role,Email=email,UserName=email,EmailConfirmed=true};
        Assert.True((await users.CreateAsync(u,"Fictional-Portal-Password-42!")).Succeeded);Assert.True((await users.AddToRoleAsync(u,role)).Succeeded);return u;
    }
    private static void Thursday(AuthFixture t)=>t.Factory.Clock.Set(new(2026,10,22,16,35,0,TimeSpan.Zero));

    [Theory]
    [InlineData("2026-10-22T19:00:00Z","2026-10-23")]
    [InlineData("2026-10-22T22:00:00Z","2026-10-26")]
    [InlineData("2026-10-23T17:00:00Z","2026-10-26")]
    [InlineData("2026-10-24T17:00:00Z","2026-10-26")]
    [InlineData("2026-10-25T21:59:59Z","2026-10-26")]
    [InlineData("2026-12-31T20:00:00Z","2027-01-01")]
    public void NextWeekdayUsesSouthAfricanCalendar(string now,string expected)=>Assert.Equal(DateOnly.Parse(expected),PortalSchoolTime.ParentNoteTarget(DateTimeOffset.Parse(now)));

    [PortalBootstrapFact]
    public async Task ScheduledNoteBecomesDueAtSchoolMidnightAndSurvivesRestartAndOverdueDays(){
        await using var t=await AuthFixture.Create();Thursday(t);var s=await Child(t);await Login(t,t.Parent);var first=await Send(t,s.Id);
        Assert.Equal("scheduled",first.Status);Assert.Equal(new DateOnly(2026,10,23),first.TargetDate);Assert.Equal(t.Factory.Clock.GetUtcNow().UtcDateTime,first.SentAt);
        await Login(t,t.Teacher);Assert.Empty((await t.Client.GetFromJsonAsync<ParentMessageWindow>(TeacherPath))!.Notes);
        t.Factory.Clock.Set(new(2026,10,22,21,59,59,TimeSpan.Zero));await Login(t,t.Teacher);Assert.Empty((await t.Client.GetFromJsonAsync<ParentMessageWindow>(TeacherPath))!.Notes);
        await Due(t,t.Teacher);var due=(await t.Client.GetFromJsonAsync<ParentMessageWindow>(TeacherPath))!;Assert.Single(due.Notes);Assert.Equal(1,due.OutstandingCount);Assert.False(due.Notes[0].IsOverdue);
        t.Factory.Clock.Advance(TimeSpan.FromDays(3));await t.RestartApi();await Login(t,t.Teacher);
        Assert.True((await t.Client.GetFromJsonAsync<ParentMessageWindow>(TeacherPath))!.Notes.Single().IsOverdue);
        Assert.True((await t.Client.GetAsync(TeacherPath)).Headers.CacheControl?.NoStore);
    }
    [PortalBootstrapFact]
    public async Task SharedTeacherAcknowledgementUpdatesOnlySendingParentAndPreservesFirstReviewer(){
        await using var t=await AuthFixture.Create();Thursday(t);var s=await Child(t);var teacher2=await User(t,"Teacher");
        await using(var scope=t.Factory.Services.CreateAsyncScope()){var db=scope.ServiceProvider.GetRequiredService<PortalDbContext>();db.StudentTeachers.Add(new(){StudentId=s.Id,TeacherUserId=teacher2.Id});await db.SaveChangesAsync();}
        await Login(t,t.Parent);var first=await Send(t,s.Id);await Due(t,t.Teacher);
        var response=await t.Client.PostAsJsonAsync(TeacherPath+$"/{first.Id}/review",new ParentMessageDecision(1));Assert.Equal(HttpStatusCode.OK,response.StatusCode);
        var reviewed=(await response.Content.ReadFromJsonAsync<ParentMessageView>())!;Assert.Equal(t.Teacher.Id,reviewed.ReviewedByUserId);Assert.Equal("reviewed",reviewed.Status);
        await Login(t,teacher2);Assert.Empty((await t.Client.GetFromJsonAsync<ParentMessageWindow>(TeacherPath))!.Notes);
        var repeated=await t.Client.PostAsJsonAsync(TeacherPath+$"/{first.Id}/review",new ParentMessageDecision(1));Assert.Equal(reviewed,(await repeated.Content.ReadFromJsonAsync<ParentMessageView>())!);
        Assert.Equal(reviewed,(await t.Client.GetFromJsonAsync<ParentMessageWindow>(TeacherPath+"?view=reviewed"))!.Notes.Single());
        await Login(t,t.Parent);Assert.Equal(reviewed,(await t.Client.GetFromJsonAsync<ParentMessageWindow>(ParentPath(s.Id)))!.Notes.Single());
        Assert.Equal(HttpStatusCode.Conflict,(await t.Client.PostAsJsonAsync($"/portal/parent/parent-notes/{first.Id}/cancel",new ParentMessageDecision(1))).StatusCode);
    }
    [PortalBootstrapFact]
    public async Task CancellationIsRetainedIdempotentAndCannotBeReviewed(){
        await using var t=await AuthFixture.Create();Thursday(t);var s=await Child(t);await Login(t,t.Parent);var first=await Send(t,s.Id);
        var path=$"/portal/parent/parent-notes/{first.Id}/cancel";var result=await t.Client.PostAsJsonAsync(path,new ParentMessageDecision(1));Assert.Equal(HttpStatusCode.OK,result.StatusCode);
        var cancelled=(await result.Content.ReadFromJsonAsync<ParentMessageView>())!;Assert.NotNull(cancelled.CancelledAt);Assert.Equal(2,cancelled.Version);
        Assert.Equal(cancelled,(await (await t.Client.PostAsJsonAsync(path,new ParentMessageDecision(1))).Content.ReadFromJsonAsync<ParentMessageView>())!);
        await Due(t,t.Teacher);Assert.Empty((await t.Client.GetFromJsonAsync<ParentMessageWindow>(TeacherPath))!.Notes);
        Assert.Equal(HttpStatusCode.Conflict,(await t.Client.PostAsJsonAsync(TeacherPath+$"/{first.Id}/review",new ParentMessageDecision(1))).StatusCode);
        await Login(t,t.Admin);Assert.Equal("cancelled",(await t.Client.GetFromJsonAsync<ParentMessageWindow>(AdminPath+"?view=all"))!.Notes.Single().Status);
    }
    [PortalBootstrapFact]
    public async Task RetriesAreIdempotentAndStaleDeliveryDatesCannotSilentlyScheduleAnotherDay(){
        await using var t=await AuthFixture.Create();Thursday(t);var s=await Child(t);await Login(t,t.Parent);var input=Input(t);
        var first=await Send(t,s.Id,input);Assert.Equal(first,await Send(t,s.Id,input));
        Assert.Equal(HttpStatusCode.Conflict,(await t.Client.PostAsJsonAsync(ParentPath(s.Id),input with {Message="Changed immutable text"})).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict,(await t.Client.PostAsJsonAsync(ParentPath(s.Id),Input(t) with {ExpectedTargetDate=new DateOnly(2026,10,26)})).StatusCode);
        await Due(t,t.Parent);Assert.Equal("awaiting_review",(await Send(t,s.Id,input)).Status);
        Assert.Single((await t.Client.GetFromJsonAsync<ParentMessageWindow>(ParentPath(s.Id)))!.Notes);
    }
    [PortalBootstrapFact]
    public async Task OtherParentsIncludingSameChildParentCannotReadOrCancelAnotherSendersMessage(){
        await using var t=await AuthFixture.Create();Thursday(t);var s=await Child(t);await Login(t,t.Parent);var first=await Send(t,s.Id);var other=await User(t,"Parent");
        await Login(t,other);Assert.Equal(HttpStatusCode.NotFound,(await t.Client.GetAsync(ParentPath(s.Id))).StatusCode);
        await using(var scope=t.Factory.Services.CreateAsyncScope()){var db=scope.ServiceProvider.GetRequiredService<PortalDbContext>();db.ParentStudents.Add(new(){StudentId=s.Id,ParentUserId=other.Id,LinkedByUserId=t.Admin.Id});await db.SaveChangesAsync();}
        Assert.Empty((await t.Client.GetFromJsonAsync<ParentMessageWindow>(ParentPath(s.Id)))!.Notes);
        Assert.Equal(HttpStatusCode.NotFound,(await t.Client.PostAsJsonAsync($"/portal/parent/parent-notes/{first.Id}/cancel",new ParentMessageDecision(1))).StatusCode);
        await Send(t,s.Id);await Login(t,t.Parent);Assert.Single((await t.Client.GetFromJsonAsync<ParentMessageWindow>(ParentPath(s.Id)))!.Notes);
    }
    [PortalBootstrapFact]
    public async Task AssignmentRemovalDepartureAndParentUnlinkRevokeReadsAndMutations(){
        await using var t=await AuthFixture.Create();Thursday(t);var s=await Child(t);await Login(t,t.Parent);var first=await Send(t,s.Id);await Due(t,t.Teacher);
        await using(var scope=t.Factory.Services.CreateAsyncScope()){var db=scope.ServiceProvider.GetRequiredService<PortalDbContext>();await db.StudentTeachers.Where(x=>x.StudentId==s.Id).ExecuteDeleteAsync();}
        Assert.Empty((await t.Client.GetFromJsonAsync<ParentMessageWindow>(TeacherPath))!.Notes);
        Assert.Equal(HttpStatusCode.NotFound,(await t.Client.PostAsJsonAsync(TeacherPath+$"/{first.Id}/review",new ParentMessageDecision(1))).StatusCode);
        await using(var scope=t.Factory.Services.CreateAsyncScope()){var db=scope.ServiceProvider.GetRequiredService<PortalDbContext>();await db.ParentStudents.Where(x=>x.StudentId==s.Id).ExecuteDeleteAsync();}
        await Login(t,t.Parent);Assert.Equal(HttpStatusCode.NotFound,(await t.Client.GetAsync(ParentPath(s.Id))).StatusCode);Assert.Equal(HttpStatusCode.NotFound,(await t.Client.PostAsJsonAsync(ParentPath(s.Id),Input(t))).StatusCode);
        await using(var scope=t.Factory.Services.CreateAsyncScope()){var db=scope.ServiceProvider.GetRequiredService<PortalDbContext>();db.ParentStudents.Add(new(){StudentId=s.Id,ParentUserId=t.Parent.Id,LinkedByUserId=t.Admin.Id});await db.SaveChangesAsync();await db.Students.Where(x=>x.Id==s.Id).ExecuteUpdateAsync(x=>x.SetProperty(s=>s.IsActive,false));}
        Assert.Equal(HttpStatusCode.NotFound,(await t.Client.GetAsync(ParentPath(s.Id))).StatusCode);await Login(t,t.Admin);Assert.Single((await t.Client.GetFromJsonAsync<ParentMessageWindow>(AdminPath+"?view=all"))!.Notes);
    }
    [PortalBootstrapFact]
    public async Task RolesCsrfValidationAndFutureReviewAreEnforced(){
        await using var t=await AuthFixture.Create();Thursday(t);var s=await Child(t);
        Assert.Equal(HttpStatusCode.Unauthorized,(await t.Client.GetAsync(TeacherPath)).StatusCode);
        await Login(t,t.Teacher);Assert.Equal(HttpStatusCode.Forbidden,(await t.Client.GetAsync(ParentPath(s.Id))).StatusCode);Assert.Equal(HttpStatusCode.Forbidden,(await t.Client.GetAsync(AdminPath)).StatusCode);
        await Login(t,t.Parent);foreach(var input in new[]{Input(t,""),Input(t," \n "),Input(t,new string('x',501)),Input(t) with {RequestId=Guid.Empty}})
            Assert.Equal(HttpStatusCode.BadRequest,(await t.Client.PostAsJsonAsync(ParentPath(s.Id),input)).StatusCode);
        t.Client.DefaultRequestHeaders.Remove("X-XSRF-TOKEN");Assert.Equal(HttpStatusCode.BadRequest,(await t.Client.PostAsJsonAsync(ParentPath(s.Id),Input(t))).StatusCode);await t.Csrf();var note=await Send(t,s.Id);
        await Login(t,t.Teacher);Assert.Equal(HttpStatusCode.Conflict,(await t.Client.PostAsJsonAsync(TeacherPath+$"/{note.Id}/review",new ParentMessageDecision(1))).StatusCode);
        await Login(t,t.Admin);Assert.Equal(HttpStatusCode.Forbidden,(await t.Client.PostAsJsonAsync(TeacherPath+$"/{note.Id}/review",new ParentMessageDecision(1))).StatusCode);
    }
    [PortalBootstrapFact]
    public async Task DatabaseGuardsPreventMessageRewritingAuditForgeryAndRuntimeDeletion(){
        await using var t=await AuthFixture.Create();Thursday(t);var s=await Child(t);await Login(t,t.Parent);var note=await Send(t,s.Id);
        await using var scope=t.Factory.Services.CreateAsyncScope();var db=scope.ServiceProvider.GetRequiredService<PortalDbContext>();var c=(NpgsqlConnection)db.Database.GetDbConnection();await using var tx=await c.BeginTransactionAsync();
        foreach(var statement in new[]{"UPDATE parent_notes SET message='Rewritten',cancelled_at=clock_timestamp() WHERE id=@id","UPDATE parent_notes SET target_date=target_date-1,cancelled_at=clock_timestamp() WHERE id=@id","DELETE FROM parent_notes WHERE id=@id"}){
            await tx.SaveAsync("rejected");await using var command=new NpgsqlCommand(statement,c,tx);command.Parameters.AddWithValue("id",note.Id);
            Assert.Equal("23514",(await Assert.ThrowsAsync<PostgresException>(()=>command.ExecuteNonQueryAsync())).SqlState);await tx.RollbackAsync("rejected");await tx.ReleaseAsync("rejected");
        }
        await tx.RollbackAsync();
    }
    [PortalBootstrapFact]
    public async Task CurrentYearHistoryRetainsUnresolvedNotesAndCurrentYearAcknowledgementsAcrossNewYear(){
        await using var t=await AuthFixture.Create();Thursday(t);var s=await Child(t);await Login(t,t.Parent);var old=await Send(t,s.Id);var unresolved=await Send(t,s.Id);
        await Due(t,t.Teacher);Assert.Equal(HttpStatusCode.OK,(await t.Client.PostAsJsonAsync(TeacherPath+$"/{old.Id}/review",new ParentMessageDecision(1))).StatusCode);
        t.Factory.Clock.Set(new(2027,1,4,7,0,0,TimeSpan.Zero));await Login(t,t.Parent);
        Assert.Equal(unresolved.Id,(await t.Client.GetFromJsonAsync<ParentMessageWindow>(ParentPath(s.Id)))!.Notes.Single().Id);
        await Login(t,t.Teacher);Assert.Equal(HttpStatusCode.OK,(await t.Client.PostAsJsonAsync(TeacherPath+$"/{unresolved.Id}/review",new ParentMessageDecision(1))).StatusCode);
        await Login(t,t.Parent);Assert.Equal("reviewed",(await t.Client.GetFromJsonAsync<ParentMessageWindow>(ParentPath(s.Id)))!.Notes.Single().Status);
    }
    [PortalBootstrapFact]
    public async Task PagesAreBoundedWithoutDuplicateRowsAndInactiveStudentsLeaveLiveAdminQueue(){
        await using var t=await AuthFixture.Create();Thursday(t);var s=await Child(t);
        await using(var scope=t.Factory.Services.CreateAsyncScope()){
            var db=scope.ServiceProvider.GetRequiredService<PortalDbContext>();
            db.ParentMessages.AddRange(Enumerable.Range(0,23).Select(i=>new ParentMessage {Id=Guid.NewGuid(),StudentId=s.Id,ParentUserId=t.Parent.Id,Message="Fictional reminder "+i}));await db.SaveChangesAsync();
        }
        await Login(t,t.Parent);var page=(await t.Client.GetFromJsonAsync<ParentMessageWindow>(ParentPath(s.Id)))!;Assert.Equal(20,page.Notes.Length);Assert.Equal(20,page.NextOffset);
        var next=(await t.Client.GetFromJsonAsync<ParentMessageWindow>(ParentPath(s.Id)+"?offset=20"))!;Assert.Equal(3,next.Notes.Length);Assert.Null(next.NextOffset);Assert.Empty(page.Notes.Select(n=>n.Id).Intersect(next.Notes.Select(n=>n.Id)));
        Assert.Equal(HttpStatusCode.BadRequest,(await t.Client.GetAsync(ParentPath(s.Id)+"?offset=-1")).StatusCode);
        await Due(t,t.Admin);Assert.Equal(23,(await t.Client.GetFromJsonAsync<ParentMessageWindow>(AdminPath))!.OutstandingCount);
        await using(var scope=t.Factory.Services.CreateAsyncScope()){await scope.ServiceProvider.GetRequiredService<PortalDbContext>().Students.Where(x=>x.Id==s.Id).ExecuteUpdateAsync(x=>x.SetProperty(n=>n.IsActive,false));}
        Assert.Equal(0,(await t.Client.GetFromJsonAsync<ParentMessageWindow>(AdminPath))!.OutstandingCount);
        Assert.Equal(20,(await t.Client.GetFromJsonAsync<ParentMessageWindow>(AdminPath+"?view=all"))!.Notes.Length);
    }

}
