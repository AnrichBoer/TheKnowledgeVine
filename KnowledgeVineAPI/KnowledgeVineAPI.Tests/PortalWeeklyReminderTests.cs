using System.Net;
using System.Net.Http.Json;
using KnowledgeVineAPI.Data;
using KnowledgeVineAPI.Services.Portal;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using static KnowledgeVineAPI.Tests.PortalAuthHttpTests;

namespace KnowledgeVineAPI.Tests;

public class PortalWeeklyReminderTests
{
    private const string AdminPath="/portal/admin/weekly-reminder";
    private const string ParentPath="/portal/parent/weekly-reminder";
    private static async Task Login(AuthFixture t, KnowledgeVineAPI.Models.Portal.PortalUser user)
    { Assert.Equal(HttpStatusCode.OK,(await t.Login(user)).StatusCode); await t.Csrf(); }
    private static SaveReminderRequest Input(AuthFixture t, string title="Sun hats", int? version=null) => new(
        PortalSchoolTime.WeekStart(t.Factory.Clock.GetUtcNow()),title,"Please bring a labelled sun hat.\nThank you!",version);
    private static async Task<ReminderWindow> Save(AuthFixture t, SaveReminderRequest input)
    {
        var response=await t.Client.PutAsJsonAsync(AdminPath,input);
        Assert.True(response.StatusCode==HttpStatusCode.OK,await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<ReminderWindow>())!;
    }

    [PortalBootstrapFact]
    public async Task ImmediateSchoolWideReminderDoesNotNeedAChildLinkAndKeepsPostedTimeAcrossEditsAndRestart()
    {
        await using var t=await AuthFixture.Create();
        t.Factory.Clock.Set(new DateTimeOffset(2026,10,20,6,15,0,TimeSpan.Zero));await Login(t,t.Admin);
        var first=(await Save(t,Input(t))).Reminder!;Assert.Equal(1,first.Version);
        Assert.Equal(first.PostedAt,first.UpdatedAt);Assert.Null(first.RemovedAt);
        t.Factory.Clock.Advance(TimeSpan.FromMinutes(5));
        var edited=(await Save(t,Input(t,"Water bottles",first.Version))).Reminder!;
        Assert.Equal(first.PostedAt,edited.PostedAt);Assert.True(edited.UpdatedAt>first.UpdatedAt);Assert.Equal(2,edited.Version);
        await t.RestartApi();await Login(t,t.Parent);
        var parent=(await t.Client.GetFromJsonAsync<ReminderWindow>(ParentPath))!;
        Assert.Equal(edited,parent.Reminder);Assert.Equal(new DateOnly(2026,10,19),parent.WeekStart);
        Assert.Empty((await t.Client.GetFromJsonAsync<ParentChildren>("/portal/parent/children"))!.Children);
        Assert.True((await t.Client.GetAsync(ParentPath)).Headers.CacheControl?.NoStore);
    }

    [PortalBootstrapFact]
    public async Task SundayReminderExpiresAtExactlyMondayMidnightInSouthAfricaAndHistoryStays()
    {
        await using var t=await AuthFixture.Create();
        t.Factory.Clock.Set(new DateTimeOffset(2026,10,25,21,58,0,TimeSpan.Zero));await Login(t,t.Admin);
        var sunday=await Save(t,Input(t));Assert.Equal(new DateTimeOffset(2026,10,25,22,0,0,TimeSpan.Zero),sunday.ExpiresAt);
        await Login(t,t.Parent);t.Factory.Clock.Advance(TimeSpan.FromSeconds(119));
        Assert.NotNull((await t.Client.GetFromJsonAsync<ReminderWindow>(ParentPath))!.Reminder);
        t.Factory.Clock.Advance(TimeSpan.FromSeconds(1));
        var monday=(await t.Client.GetFromJsonAsync<ReminderWindow>(ParentPath))!;Assert.Null(monday.Reminder);
        Assert.Equal(new DateOnly(2026,10,26),monday.WeekStart);
        await Login(t,t.Admin);
        Assert.Equal(HttpStatusCode.Conflict,(await t.Client.PutAsJsonAsync(AdminPath,new SaveReminderRequest(sunday.WeekStart,"Late draft","Do not carry this forward",sunday.Reminder!.Version))).StatusCode);
        await Save(t,Input(t,"New week"));
        await using var scope=t.Factory.Services.CreateAsyncScope();Assert.Equal(2,await scope.ServiceProvider.GetRequiredService<PortalDbContext>().WeeklyReminders.CountAsync());
    }

    [PortalBootstrapFact]
    public async Task RemovedRemindersAreHiddenAndRetainedAndRepublishingPreservesOriginalTimestamp()
    {
        await using var t=await AuthFixture.Create();await Login(t,t.Admin);var first=await Save(t,Input(t));
        t.Factory.Clock.Advance(TimeSpan.FromMinutes(1));
        var remove=await t.Client.PostAsJsonAsync(AdminPath+"/remove",new RemoveReminderRequest(first.WeekStart,first.Reminder!.Version));
        Assert.Equal(HttpStatusCode.OK,remove.StatusCode);var removed=(await remove.Content.ReadFromJsonAsync<ReminderWindow>())!;
        Assert.NotNull(removed.Reminder!.RemovedAt);Assert.Equal(first.Reminder.PostedAt,removed.Reminder.PostedAt);
        await Login(t,t.Parent);Assert.Null((await t.Client.GetFromJsonAsync<ReminderWindow>(ParentPath))!.Reminder);
        await Login(t,t.Admin);t.Factory.Clock.Advance(TimeSpan.FromMinutes(1));
        Assert.Equal(HttpStatusCode.Conflict,(await t.Client.PutAsJsonAsync(AdminPath,Input(t,version:first.Reminder.Version))).StatusCode);
        var republished=await Save(t,Input(t,version:removed.Reminder.Version));
        Assert.Null(republished.Reminder!.RemovedAt);Assert.Equal(first.Reminder.PostedAt,republished.Reminder.PostedAt);
        await using var scope=t.Factory.Services.CreateAsyncScope();Assert.Equal(1,await scope.ServiceProvider.GetRequiredService<PortalDbContext>().WeeklyReminders.CountAsync());
    }

    [PortalBootstrapFact]
    public async Task StaleEditsDuplicatePublishesAndStaleRemovalsCannotOverwriteTheCurrentReminder()
    {
        await using var t=await AuthFixture.Create();await Login(t,t.Admin);var first=(await Save(t,Input(t))).Reminder!;
        Assert.Equal(HttpStatusCode.Conflict,(await t.Client.PutAsJsonAsync(AdminPath,Input(t,"Duplicate"))).StatusCode);
        var next=(await Save(t,Input(t,"Newer title",first.Version))).Reminder!;
        Assert.Equal(HttpStatusCode.Conflict,(await t.Client.PutAsJsonAsync(AdminPath,Input(t,"Stale title",first.Version))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict,(await t.Client.PostAsJsonAsync(AdminPath+"/remove",new RemoveReminderRequest(next.WeekStart,first.Version))).StatusCode);
        Assert.Equal(next,(await t.Client.GetFromJsonAsync<ReminderWindow>(AdminPath))!.Reminder);
    }

    [PortalBootstrapFact]
    public async Task RoleSessionAndCsrfChecksProtectReminderReadsAndWrites()
    {
        await using var t=await AuthFixture.Create();
        Assert.Equal(HttpStatusCode.Unauthorized,(await t.Client.GetAsync(AdminPath)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,(await t.Client.GetAsync(ParentPath)).StatusCode);
        await Login(t,t.Teacher);
        Assert.Equal(HttpStatusCode.Forbidden,(await t.Client.GetAsync(ParentPath)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,(await t.Client.PutAsJsonAsync(AdminPath,Input(t))).StatusCode);
        await Login(t,t.Parent);
        Assert.Equal(HttpStatusCode.Forbidden,(await t.Client.GetAsync(AdminPath)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,(await t.Client.PostAsJsonAsync(AdminPath+"/remove",new RemoveReminderRequest(Input(t).WeekStart,1))).StatusCode);
        await Login(t,t.Admin);t.Client.DefaultRequestHeaders.Remove("X-XSRF-TOKEN");
        Assert.Equal(HttpStatusCode.BadRequest,(await t.Client.PutAsJsonAsync(AdminPath,Input(t))).StatusCode);
        await t.Csrf();await Save(t,Input(t));await Login(t,t.Parent);
        await t.ChangeUser(t.Parent.Id,async (users,user)=> { user.IsActive=false; Assert.True((await users.UpdateAsync(user)).Succeeded); });
        Assert.Equal(HttpStatusCode.Unauthorized,(await t.Client.GetAsync(ParentPath)).StatusCode);
    }

    [PortalBootstrapFact]
    public async Task InvalidContentAndWrongWeeksCannotCreateReminderRows()
    {
        await using var t=await AuthFixture.Create();await Login(t,t.Admin);
        foreach(var input in new[]{Input(t," "),Input(t,new string('x',121)),Input(t) with {Message="\n "},Input(t) with {Message=new string('x',1001)}})
            Assert.Equal(HttpStatusCode.BadRequest,(await t.Client.PutAsJsonAsync(AdminPath,input)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict,(await t.Client.PutAsJsonAsync(AdminPath,Input(t) with {WeekStart=Input(t).WeekStart!.Value.AddDays(7)})).StatusCode);
        Assert.Null((await t.Client.GetFromJsonAsync<ReminderWindow>(AdminPath))!.Reminder);
    }

    [Theory]
    [InlineData("2026-10-25T21:59:59Z","2026-10-19","2026-10-25T22:00:00Z")]
    [InlineData("2026-10-25T22:00:00Z","2026-10-26","2026-11-01T22:00:00Z")]
    [InlineData("2027-01-01T07:00:00Z","2026-12-28","2027-01-03T22:00:00Z")]
    public void SchoolWeeksUseSouthAfricanCalendarEvenAcrossUtcAndYearBoundaries(string now,string monday,string expiry)
    { var week=PortalSchoolTime.WeekStart(DateTimeOffset.Parse(now));Assert.Equal(DateOnly.Parse(monday),week);Assert.Equal(DateTimeOffset.Parse(expiry),PortalSchoolTime.WeekExpiry(week)); }

    [PortalBootstrapFact]
    public async Task DatabaseRulesProtectThePublisherOriginalTimestampContentAndWeek()
    {
        // A current-week reminder may already exist in the working database. Use the
        // same isolated temporary table/rules as HTTP checks, never that live row.
        await using var t=await AuthFixture.Create();await Login(t,t.Admin);var reminder=(await Save(t,Input(t))).Reminder!;
        await using var scope=t.Factory.Services.CreateAsyncScope();var db=scope.ServiceProvider.GetRequiredService<PortalDbContext>();
        var connection=(NpgsqlConnection)db.Database.GetDbConnection();await using var transaction=await connection.BeginTransactionAsync();
        foreach(var (state,statement) in new[]{
            ("42501","UPDATE weekly_reminders SET title='Teacher edit',updated_by_user_id=@teacher WHERE id=@id"),
            ("23514","UPDATE weekly_reminders SET posted_at=posted_at-interval '1 minute' WHERE id=@id"),
            ("23514","UPDATE weekly_reminders SET title=' ' WHERE id=@id"),
            ("23514","UPDATE weekly_reminders SET week_start=week_start+7 WHERE id=@id")})
        {
            await transaction.SaveAsync("rejected_write");
            await using var command=new NpgsqlCommand(statement,connection,transaction);
            command.Parameters.AddWithValue("id",reminder.Id);command.Parameters.AddWithValue("teacher",t.Teacher.Id);
            var error=await Assert.ThrowsAsync<PostgresException>(()=>command.ExecuteNonQueryAsync());Assert.Equal(state,error.SqlState);
            await transaction.RollbackAsync("rejected_write");await transaction.ReleaseAsync("rejected_write");
        }
        await transaction.RollbackAsync();
        Assert.Equal(reminder,(await t.Client.GetFromJsonAsync<ReminderWindow>(AdminPath))!.Reminder);
    }
}
