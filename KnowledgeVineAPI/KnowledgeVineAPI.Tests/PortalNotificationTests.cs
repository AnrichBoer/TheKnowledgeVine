using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using KnowledgeVineAPI.Data;
using KnowledgeVineAPI.Models.Portal;
using KnowledgeVineAPI.Services.Portal;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static KnowledgeVineAPI.Tests.PortalAuthHttpTests;

namespace KnowledgeVineAPI.Tests;

internal sealed class CapturingAlerts:IPortalNotificationTransport
{
    public List<(string Channel,string Recipient,Guid Message)> Calls {get;}=[];
    public Queue<NotificationSendResult> Results {get;}=new();
    private NotificationSendResult Result(string channel,string recipient,Guid message){Calls.Add((channel,recipient,message));return Results.Count>0?Results.Dequeue():new("preview");}
    public Task<NotificationSendResult> Push(PushRegistration target,string recipient,Guid message,DateTime expires,CancellationToken ct)=>Task.FromResult(Result("push",recipient,message));
    public Task<NotificationSendResult> Email(string recipient,Guid message,CancellationToken ct)=>Task.FromResult(Result("email",recipient,message));
}

public class PortalNotificationTests
{
    private static async Task Parent(AuthFixture f){Assert.Equal(HttpStatusCode.OK,(await f.Login(f.Parent)).StatusCode);await f.Csrf();}
    private static async Task<ParentNotificationSettings> Preferences(AuthFixture f,bool push=false,bool email=true,int version=0){
        var r=await f.Client.PutAsJsonAsync("/portal/notifications/preferences",new NotificationPreferenceRequest(push,email,version));Assert.True(r.IsSuccessStatusCode,await r.Content.ReadAsStringAsync());return (await r.Content.ReadFromJsonAsync<ParentNotificationSettings>())!;
    }
    private static void Hour(AuthFixture f,int hour){var date=PortalSchoolTime.Date(f.Factory.Clock.GetUtcNow());var target=TimeZoneInfo.ConvertTimeToUtc(date.ToDateTime(new TimeOnly(hour,0)),PortalSchoolTime.Zone);f.Factory.Clock.Advance(target-f.Factory.Clock.GetUtcNow().UtcDateTime);}
    private static PushRegistration Registration(string? endpoint=null){using var ec=ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);var p=ec.ExportParameters(false);return new(endpoint??"https://fcm.googleapis.com/fcm/send/fictional-"+Guid.NewGuid().ToString("N"),new(WebEncoders.Base64UrlEncode([4,..p.Q.X!,..p.Q.Y!]),WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(16))));}
    private static async Task<Student> Approved(AuthFixture f,PortalDbContext db,IServiceProvider services,DateOnly? date=null){
        var child=new Student{FirstName="Fictional",LastName="Alerts",Teachers=[new(){TeacherUserId=f.Teacher.Id}]};db.Students.Add(child);await db.SaveChangesAsync();db.ParentStudents.Add(new(){ParentUserId=f.Parent.Id,StudentId=child.Id,LinkedByUserId=f.Admin.Id});await db.SaveChangesAsync();
        var editor=await services.GetRequiredService<PortalTeacherService>().SaveAsync(f.Teacher.Id,child.Id,new(date??PortalSchoolTime.Date(f.Factory.Clock.GetUtcNow()),"Private information must never enter a notification",true,null),default);
        var revision=await db.DailyUpdateRevisions.SingleAsync(r=>r.DailyUpdateId==editor.Note!.Id);
        await services.GetRequiredService<PortalNoteReviewService>().ReviewAsync(f.Admin.Id,editor.Note!.Id,new(revision.Id,editor.Note.Version,revision.Version,"approved"),default);return child;
    }

    [PortalBootstrapFact]
    public async Task PreferencesDefaultOffAndRequireParentCsrfAndExpectedVersion(){
        await using var f=await AuthFixture.Create();Assert.Equal(HttpStatusCode.Unauthorized,(await f.Client.GetAsync("/portal/notifications/preferences")).StatusCode);
        foreach(var user in new[]{f.Teacher,f.Admin}){await f.Login(user);Assert.Equal(HttpStatusCode.Forbidden,(await f.Client.GetAsync("/portal/notifications/preferences")).StatusCode);await f.SignOut();}
        await Parent(f);var d=(await f.Client.GetFromJsonAsync<ParentNotificationSettings>("/portal/notifications/preferences"))!;Assert.False(d.PushEnabled);Assert.False(d.EmailFallbackEnabled);Assert.Equal(0,d.Version);Assert.Equal("Preview",d.Mode);
        f.Client.DefaultRequestHeaders.Remove("X-XSRF-TOKEN");Assert.Equal(HttpStatusCode.BadRequest,(await f.Client.PutAsJsonAsync("/portal/notifications/preferences",new NotificationPreferenceRequest(false,true,0))).StatusCode);await f.Csrf();
        Assert.Equal(1,(await Preferences(f)).Version);Assert.Equal(HttpStatusCode.Conflict,(await f.Client.PutAsJsonAsync("/portal/notifications/preferences",new NotificationPreferenceRequest(true,false,0))).StatusCode);
        Assert.Empty(f.Factory.Alerts.Calls);Assert.Empty(f.Factory.Mail.Messages);
    }

    [PortalBootstrapFact]
    public async Task SubscriptionsAreEncryptedValidatedAndRevokedOnExplicitLogout(){
        await using var f=await AuthFixture.Create();await Parent(f);await Preferences(f,push:true,email:false);var registration=Registration();
        var r=await f.Client.PostAsJsonAsync("/portal/notifications/subscription",registration);Assert.True(r.IsSuccessStatusCode,await r.Content.ReadAsStringAsync());var d=(await r.Content.ReadFromJsonAsync<ParentNotificationSettings>())!;Assert.Equal(1,d.ActiveDevices);Assert.True(d.CurrentDeviceRegistered);
        await using var scope=f.Factory.Services.CreateAsyncScope();var db=scope.ServiceProvider.GetRequiredService<PortalDbContext>();var row=await db.PushSubscriptions.AsNoTracking().SingleAsync();Assert.DoesNotContain(registration.Endpoint,row.ProtectedSubscription);Assert.DoesNotContain(registration.Keys.Auth,row.ProtectedSubscription);
        foreach(var url in new[]{"http://127.0.0.1/test","https://127.0.0.1/test","https://fcm.googleapis.com.attacker.test/test","https://evilpush.apple.com/test","https://name:secret@fcm.googleapis.com/test","https://fcm.googleapis.com:444/test"})
            Assert.Equal(HttpStatusCode.BadRequest,(await f.Client.PostAsJsonAsync("/portal/notifications/subscription",Registration(url))).StatusCode);
        await f.SignOut();Assert.NotNull((await db.PushSubscriptions.AsNoTracking().SingleAsync()).RevokedAt);Assert.Empty(f.Factory.Alerts.Calls);
    }

    [PortalBootstrapFact]
    public async Task DailyGenerationWaitsForSixteenGroupsChildrenAndSurvivesFreshServiceScopes(){
        await using var f=await AuthFixture.Create();Hour(f,15);await Parent(f);await Preferences(f);
        await using(var scope=f.Factory.Services.CreateAsyncScope()){
            var db=scope.ServiceProvider.GetRequiredService<PortalDbContext>();await Approved(f,db,scope.ServiceProvider);await Approved(f,db,scope.ServiceProvider);
            Assert.Equal(0,await scope.ServiceProvider.GetRequiredService<PortalNotificationDispatcher>().Generate(default));
        }
        Hour(f,16);
        await using(var scope=f.Factory.Services.CreateAsyncScope()){
            var worker=scope.ServiceProvider.GetRequiredService<PortalNotificationDispatcher>();Assert.Equal(1,await worker.Generate(default));Assert.Equal(0,await worker.Generate(default));
        }
        await using(var scope=f.Factory.Services.CreateAsyncScope()){
            Assert.True(await scope.ServiceProvider.GetRequiredService<PortalNotificationDispatcher>().ProcessNext(default));var db=scope.ServiceProvider.GetRequiredService<PortalDbContext>();
            Assert.Equal("preview",(await db.NotificationOutbox.AsNoTracking().SingleAsync()).State);Assert.Single(await db.NotificationDeliveries.ToArrayAsync());
        }
        Assert.Equal("email",Assert.Single(f.Factory.Alerts.Calls).Channel);Assert.Empty(f.Factory.Mail.Messages);
    }

    [PortalBootstrapFact]
    public async Task LateBackdatedApprovalsNotifyOnAvailabilityDayWithoutReplayingHistory(){
        await using var f=await AuthFixture.Create();Hour(f,16);await Parent(f);await Preferences(f);f.Factory.Clock.Advance(TimeSpan.FromMinutes(1));
        await using var scope=f.Factory.Services.CreateAsyncScope();var db=scope.ServiceProvider.GetRequiredService<PortalDbContext>();
        await Approved(f,db,scope.ServiceProvider,PortalSchoolTime.Date(f.Factory.Clock.GetUtcNow()).AddDays(-2));var worker=scope.ServiceProvider.GetRequiredService<PortalNotificationDispatcher>();
        Assert.Equal(1,await worker.Generate(default));Assert.True(await worker.ProcessNext(default));Assert.Equal(0,await worker.Generate(default));Assert.Single(f.Factory.Alerts.Calls);
        var batch=await db.NotificationOutbox.AsNoTracking().SingleAsync();Assert.Equal(PortalSchoolTime.Date(f.Factory.Clock.GetUtcNow()),batch.SchoolDate);
    }

    [PortalBootstrapFact]
    public async Task OptInDoesNotGenerateAlertsForAlreadyAvailableHistory(){
        await using var f=await AuthFixture.Create();Hour(f,16);
        await using var scope=f.Factory.Services.CreateAsyncScope();var db=scope.ServiceProvider.GetRequiredService<PortalDbContext>();await Approved(f,db,scope.ServiceProvider);
        f.Factory.Clock.Advance(TimeSpan.FromMinutes(1));await Parent(f);await Preferences(f);
        Assert.Equal(0,await scope.ServiceProvider.GetRequiredService<PortalNotificationDispatcher>().Generate(default));Assert.Empty(f.Factory.Alerts.Calls);
    }

    [PortalBootstrapFact]
    public async Task RemovingFamilyAccessAfterEnqueueSuppressesDispatch(){
        await using var f=await AuthFixture.Create();Hour(f,16);await Parent(f);await Preferences(f);f.Factory.Clock.Advance(TimeSpan.FromSeconds(1));
        await using var scope=f.Factory.Services.CreateAsyncScope();var db=scope.ServiceProvider.GetRequiredService<PortalDbContext>();await Approved(f,db,scope.ServiceProvider);var worker=scope.ServiceProvider.GetRequiredService<PortalNotificationDispatcher>();Assert.Equal(1,await worker.Generate(default));
        await db.ParentStudents.ExecuteDeleteAsync();Assert.True(await worker.ProcessNext(default));Assert.Equal("suppressed",(await db.NotificationOutbox.AsNoTracking().SingleAsync()).State);Assert.Empty(f.Factory.Alerts.Calls);
    }

    [PortalBootstrapFact]
    public async Task DefiniteRetryUsesSameBatchAndUncertainAcceptanceIsNotResent(){
        await using var f=await AuthFixture.Create();Hour(f,16);await Parent(f);await Preferences(f);f.Factory.Clock.Advance(TimeSpan.FromSeconds(1));
        await using var scope=f.Factory.Services.CreateAsyncScope();var db=scope.ServiceProvider.GetRequiredService<PortalDbContext>();await Approved(f,db,scope.ServiceProvider);var worker=scope.ServiceProvider.GetRequiredService<PortalNotificationDispatcher>();await worker.Generate(default);
        f.Factory.Alerts.Results.Enqueue(new("retry","smtp_retry"));Assert.True(await worker.ProcessNext(default));Assert.False(await worker.ProcessNext(default));
        f.Factory.Clock.Advance(TimeSpan.FromMinutes(5));f.Factory.Alerts.Results.Enqueue(new("uncertain","email_acceptance_unknown"));Assert.True(await worker.ProcessNext(default));
        f.Factory.Clock.Advance(TimeSpan.FromMinutes(5));Assert.False(await worker.ProcessNext(default));Assert.Equal(2,f.Factory.Alerts.Calls.Count);Assert.Equal(f.Factory.Alerts.Calls[0].Message,f.Factory.Alerts.Calls[1].Message);
        Assert.Equal("uncertain",(await db.NotificationOutbox.AsNoTracking().SingleAsync()).State);
    }

    [PortalBootstrapFact]
    public async Task DeadPushCanUseOptedInEmailFallbackButAnAcceptedPushCannot(){
        await using var f=await AuthFixture.Create();Hour(f,16);await Parent(f);await Preferences(f,true,true);Assert.Equal(HttpStatusCode.OK,(await f.Client.PostAsJsonAsync("/portal/notifications/subscription",Registration())).StatusCode);f.Factory.Clock.Advance(TimeSpan.FromSeconds(1));
        await using var scope=f.Factory.Services.CreateAsyncScope();var db=scope.ServiceProvider.GetRequiredService<PortalDbContext>();await Approved(f,db,scope.ServiceProvider);var worker=scope.ServiceProvider.GetRequiredService<PortalNotificationDispatcher>();await worker.Generate(default);
        f.Factory.Alerts.Results.Enqueue(new("gone","subscription_expired"));Assert.True(await worker.ProcessNext(default));Assert.Equal(new[]{"push","email"},f.Factory.Alerts.Calls.Select(c=>c.Channel));Assert.NotNull((await db.PushSubscriptions.AsNoTracking().SingleAsync()).RevokedAt);
    }
    [PortalBootstrapFact]
    public async Task AcceptedPushDoesNotAlsoSendEmailAndDisableAllRevokesDevices(){
        await using var f=await AuthFixture.Create();Hour(f,16);await Parent(f);await Preferences(f,true,true);Assert.Equal(HttpStatusCode.OK,(await f.Client.PostAsJsonAsync("/portal/notifications/subscription",Registration())).StatusCode);f.Factory.Clock.Advance(TimeSpan.FromSeconds(1));
        await using var scope=f.Factory.Services.CreateAsyncScope();var db=scope.ServiceProvider.GetRequiredService<PortalDbContext>();await Approved(f,db,scope.ServiceProvider);var worker=scope.ServiceProvider.GetRequiredService<PortalNotificationDispatcher>();await worker.Generate(default);
        f.Factory.Alerts.Results.Enqueue(new("sent"));Assert.True(await worker.ProcessNext(default));Assert.Equal("push",Assert.Single(f.Factory.Alerts.Calls).Channel);
        Assert.Equal(HttpStatusCode.OK,(await f.Client.PostAsJsonAsync("/portal/notifications/disable-all",new{})).StatusCode);var preference=await db.NotificationPreferences.AsNoTracking().SingleAsync();Assert.False(preference.PushEnabled);Assert.False(preference.EmailFallbackEnabled);Assert.NotNull((await db.PushSubscriptions.AsNoTracking().SingleAsync()).RevokedAt);
    }
    [PortalBootstrapFact]
    public async Task AWorkerRestartDoesNotResendAnAttemptWithUnknownOutcome(){
        await using var f=await AuthFixture.Create();Hour(f,16);await Parent(f);await Preferences(f);f.Factory.Clock.Advance(TimeSpan.FromSeconds(1));
        await using var scope=f.Factory.Services.CreateAsyncScope();var db=scope.ServiceProvider.GetRequiredService<PortalDbContext>();await Approved(f,db,scope.ServiceProvider);var worker=scope.ServiceProvider.GetRequiredService<PortalNotificationDispatcher>();await worker.Generate(default);var row=await db.NotificationOutbox.AsNoTracking().SingleAsync();
        var now=f.Factory.Clock.GetUtcNow().UtcDateTime;await db.NotificationOutbox.Where(o=>o.Id==row.Id).ExecuteUpdateAsync(u=>u.SetProperty(o=>o.State,"processing").SetProperty(o=>o.LeaseId,Guid.NewGuid()).SetProperty(o=>o.LeaseUntil,now.AddMinutes(-1)));
        db.NotificationDeliveries.Add(new(){OutboxId=row.Id,Channel="email",TargetKey="account",State="attempting",Attempts=1,UpdatedAt=now});await db.SaveChangesAsync();
        Assert.True(await worker.ProcessNext(default));Assert.Empty(f.Factory.Alerts.Calls);Assert.Equal("uncertain",(await db.NotificationOutbox.AsNoTracking().SingleAsync()).State);
    }

    [PortalBootstrapFact]
    public async Task SigningIntoAnotherAccountRevokesThePreviousDeviceOwnerWithoutNeedingTheirSession(){
        await using var f=await AuthFixture.Create();await Parent(f);await Preferences(f,true,false);Assert.Equal(HttpStatusCode.OK,(await f.Client.PostAsJsonAsync("/portal/notifications/subscription",Registration())).StatusCode);
        Assert.Equal(HttpStatusCode.OK,(await f.Login(f.Teacher)).StatusCode);
        await using var scope=f.Factory.Services.CreateAsyncScope();Assert.NotNull((await scope.ServiceProvider.GetRequiredService<PortalDbContext>().PushSubscriptions.AsNoTracking().SingleAsync()).RevokedAt);
    }

    [PortalBootstrapFact]
    public async Task RevokingARetryingDeviceDoesNotKeepItsBatchPendingAndCanUseChosenFallback(){
        await using var f=await AuthFixture.Create();Hour(f,16);await Parent(f);await Preferences(f,true,true);Assert.Equal(HttpStatusCode.OK,(await f.Client.PostAsJsonAsync("/portal/notifications/subscription",Registration())).StatusCode);f.Factory.Clock.Advance(TimeSpan.FromSeconds(1));
        await using var scope=f.Factory.Services.CreateAsyncScope();var db=scope.ServiceProvider.GetRequiredService<PortalDbContext>();await Approved(f,db,scope.ServiceProvider);var worker=scope.ServiceProvider.GetRequiredService<PortalNotificationDispatcher>();await worker.Generate(default);
        f.Factory.Alerts.Results.Enqueue(new("retry","push_provider_retry"));Assert.True(await worker.ProcessNext(default));
        await db.PushSubscriptions.ExecuteUpdateAsync(u=>u.SetProperty(s=>s.RevokedAt,f.Factory.Clock.GetUtcNow().UtcDateTime));f.Factory.Clock.Advance(TimeSpan.FromMinutes(5));
        Assert.True(await worker.ProcessNext(default));Assert.Equal(new[]{"push","email"},f.Factory.Alerts.Calls.Select(c=>c.Channel));Assert.Equal("preview",(await db.NotificationOutbox.AsNoTracking().SingleAsync()).State);
    }

}
