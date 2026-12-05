using System.Net;
using System.Net.Http.Json;
using KnowledgeVineAPI.Data;
using KnowledgeVineAPI.Models.Portal;
using KnowledgeVineAPI.Services.Portal;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static KnowledgeVineAPI.Tests.PortalAuthHttpTests;

namespace KnowledgeVineAPI.Tests;

public class PortalTodayTests
{
    [PortalBootstrapFact]
    public async Task TodayIsAdminOnlyAndCountsAllDueMessagesRatherThanJustTheFirstPage(){
        await using var f=await AuthFixture.Create();Assert.Equal(HttpStatusCode.Unauthorized,(await f.Client.GetAsync("/portal/admin/today")).StatusCode);
        foreach(var user in new[]{f.Parent,f.Teacher}){await f.Login(user);Assert.Equal(HttpStatusCode.Forbidden,(await f.Client.GetAsync("/portal/admin/today")).StatusCode);await f.SignOut();}
        await using var scope=f.Factory.Services.CreateAsyncScope();var db=scope.ServiceProvider.GetRequiredService<PortalDbContext>();
        var child=new Student{FirstName="Today",LastName="Fictional",Teachers=[new(){TeacherUserId=f.Teacher.Id}]};db.Students.Add(child);await db.SaveChangesAsync();
        db.ParentStudents.Add(new(){StudentId=child.Id,ParentUserId=f.Parent.Id,LinkedByUserId=f.Admin.Id});await db.SaveChangesAsync();
        var messages=scope.ServiceProvider.GetRequiredService<PortalParentMessageService>();var date=PortalSchoolTime.ParentNoteTarget(f.Factory.Clock.GetUtcNow());
        for(var i=0;i<23;i++)await messages.SendAsync(f.Parent.Id,child.Id,new(Guid.NewGuid(),"Fictional reminder",date),default);
        var target=TimeZoneInfo.ConvertTimeToUtc(date.ToDateTime(new TimeOnly(10,0)),PortalSchoolTime.Zone);f.Factory.Clock.Advance(target-f.Factory.Clock.GetUtcNow().UtcDateTime);
        await f.Login(f.Admin);var response=await f.Client.GetAsync("/portal/admin/today");Assert.True(response.Headers.CacheControl?.NoStore);var today=(await response.Content.ReadFromJsonAsync<AdminToday>())!;
        Assert.Equal(23,today.ParentNotesOutstanding);Assert.Equal(1,today.Students);Assert.Equal(1,today.TeacherOutstanding);Assert.Equal(0,today.NotesAwaitingReview);Assert.Equal(date,today.Date);
        child.IsActive=false;await db.SaveChangesAsync();var next=(await f.Client.GetFromJsonAsync<AdminToday>("/portal/admin/today"))!;Assert.Equal(0,next.ParentNotesOutstanding);Assert.Equal(0,next.Students);
    }
}
