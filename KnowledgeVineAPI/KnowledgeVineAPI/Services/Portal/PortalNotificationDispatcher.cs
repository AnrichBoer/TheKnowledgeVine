using System.Security.Cryptography;
using KnowledgeVineAPI.Data;
using KnowledgeVineAPI.Models.Portal;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace KnowledgeVineAPI.Services.Portal;

public sealed class PortalNotificationDispatcher(PortalDbContext db,PortalNotificationOptions options,PortalNotificationService settings,
    PortalParentService parents,PortalPhotoService photos,IPortalNotificationTransport transport,TimeProvider clock)
{
    private DateTime Now=>clock.GetUtcNow().UtcDateTime;
    private static DateTime DayStart(DateOnly date)=>TimeZoneInfo.ConvertTimeToUtc(date.ToDateTime(TimeOnly.MinValue),PortalSchoolTime.Zone);
    private async Task<bool> Eligible(Guid parent,ParentNotificationPreference? preference,DateOnly date,CancellationToken ct){
        if(preference==null||(!preference.PushEnabled&&!preference.EmailFallbackEnabled)||options.ActivatedAt==null||date!=PortalSchoolTime.Date(clock.GetUtcNow())||!await settings.ReadyParents().AnyAsync(u=>u.Id==parent,ct))return false;
        var from=new[]{DayStart(date),options.ActivatedAt.Value,preference.EnabledAt}.Max();var end=DayStart(date.AddDays(1));
        return await parents.HasNotificationContent(parent,from,end,ct)||await photos.HasNotificationContent(parent,from,end,ct);
    }
    public async Task<int> Generate(CancellationToken ct){
        if(!options.Enabled||!options.Generate||options.ActivatedAt==null||options.ActivatedAt>Now||TimeZoneInfo.ConvertTime(clock.GetUtcNow(),PortalSchoolTime.Zone).Hour<16)return 0;
        var date=PortalSchoolTime.Date(clock.GetUtcNow());var count=0;
        var preferences=await db.NotificationPreferences.AsNoTracking().Where(p=>p.PushEnabled||p.EmailFallbackEnabled).ToArrayAsync(ct);
        foreach(var preference in preferences){
            if(await db.NotificationOutbox.AnyAsync(o=>o.UserId==preference.UserId&&o.SchoolDate==date,ct)||
                (!preference.EmailFallbackEnabled&&!await db.PushSubscriptions.AnyAsync(s=>s.UserId==preference.UserId&&s.RevokedAt==null&&s.KeyId==options.KeyId,ct))||
                !await Eligible(preference.UserId,preference,date,ct))continue;
            var row=new PortalNotificationOutbox{UserId=preference.UserId,SchoolDate=date,CreatedAt=Now,NextAttemptAt=Now,ExpiresAt=DayStart(date.AddDays(1))};
            db.NotificationOutbox.Add(row);
            try{await db.SaveChangesAsync(ct);count++;}catch(DbUpdateException e)when(e.InnerException is PostgresException{SqlState:"23505"}){/* Another worker generated the same parent's day. */}
            finally{db.Entry(row).State=EntityState.Detached;}
        }return count;
    }
    private async Task<PortalNotificationOutbox?> Claim(CancellationToken ct){
        var now=Now;await using var tx=await db.Database.BeginTransactionAsync(ct);
        var row=await db.NotificationOutbox.FromSqlInterpolated($"SELECT * FROM notification_outbox WHERE (state='pending' AND next_attempt_at<={now}) OR (state='processing' AND lease_until<={now}) ORDER BY next_attempt_at,id LIMIT 1 FOR UPDATE SKIP LOCKED").AsNoTracking().SingleOrDefaultAsync(ct);
        if(row==null){await tx.CommitAsync(ct);return null;}
        row.LeaseId=Guid.NewGuid();row.LeaseUntil=now.AddMinutes(3);row.State="processing";
        await db.NotificationOutbox.Where(o=>o.Id==row.Id).ExecuteUpdateAsync(u=>u.SetProperty(o=>o.State,"processing").SetProperty(o=>o.LeaseId,row.LeaseId).SetProperty(o=>o.LeaseUntil,row.LeaseUntil),ct);
        await tx.CommitAsync(ct);return row;
    }
    private async Task Finish(PortalNotificationOutbox row,string state,CancellationToken ct){
        var done=state=="pending"?(DateTime?)null:Now;var next=Now.AddMinutes(5);
        await db.NotificationOutbox.Where(o=>o.Id==row.Id&&o.LeaseId==row.LeaseId).ExecuteUpdateAsync(u=>u.SetProperty(o=>o.State,state)
            .SetProperty(o=>o.FinishedAt,done).SetProperty(o=>o.NextAttemptAt,next).SetProperty(o=>o.LeaseId,(Guid?)null).SetProperty(o=>o.LeaseUntil,(DateTime?)null),ct);
    }
    public async Task<bool> ProcessNext(CancellationToken ct){
        if(!options.Enabled||(!options.Preview&&!options.Send))return false;
        var row=await Claim(ct);if(row==null)return false;
        var preference=await db.NotificationPreferences.AsNoTracking().SingleOrDefaultAsync(p=>p.UserId==row.UserId,ct);
        if(row.ExpiresAt<=Now||!await Eligible(row.UserId,preference,row.SchoolDate,ct)){await Finish(row,"suppressed",ct);return true;}
        var recipient=await settings.ReadyParents().Where(u=>u.Id==row.UserId).Select(u=>u.Email!).SingleAsync(ct);
        var waiting=await db.NotificationDeliveries.AsNoTracking().Where(d=>d.OutboxId==row.Id&&(d.State=="pending"||d.State=="retry"||d.State=="attempting")).ToArrayAsync(ct);
        foreach(var old in waiting){
            // After a crash, an in-flight attempt is ambiguous even if its device was since revoked.
            if(old.State=="attempting"){
                await db.NotificationDeliveries.Where(d=>d.Id==old.Id).ExecuteUpdateAsync(u=>u.SetProperty(d=>d.State,"uncertain").SetProperty(d=>d.ErrorCode,"worker_interrupted").SetProperty(d=>d.UpdatedAt,Now),ct);continue;
            }
            var usable=old.Channel=="email"?preference!.EmailFallbackEnabled:preference!.PushEnabled&&Guid.TryParseExact(old.TargetKey,"N",out var id)&&
                await db.PushSubscriptions.AnyAsync(s=>s.Id==id&&s.UserId==row.UserId&&s.RevokedAt==null&&s.KeyId==options.KeyId,ct);
            if(!usable)await db.NotificationDeliveries.Where(d=>d.Id==old.Id).ExecuteUpdateAsync(u=>u.SetProperty(d=>d.State,"suppressed").SetProperty(d=>d.ErrorCode,"target_disabled").SetProperty(d=>d.UpdatedAt,Now),ct);
        }
        var states=new List<string>();
        if(preference!.PushEnabled){
            var devices=await db.PushSubscriptions.AsNoTracking().Where(s=>s.UserId==row.UserId&&s.RevokedAt==null&&s.KeyId==options.KeyId).OrderBy(s=>s.CreatedAt).Take(5).ToArrayAsync(ct);
            foreach(var device in devices){
                var result=await Deliver(row,"push",device.Id.ToString("N"),async()=>{
                    if(!await db.PushSubscriptions.AnyAsync(s=>s.Id==device.Id&&s.UserId==row.UserId&&s.RevokedAt==null&&s.KeyId==options.KeyId,ct))return new("suppressed","device_revoked");
                    try{return await transport.Push(settings.Unprotect(device),recipient,row.Id,row.ExpiresAt,ct);}catch(CryptographicException){return new("failed","subscription_key_unavailable");}
                },ct);states.Add(result);
                if(result=="gone")await db.PushSubscriptions.Where(s=>s.Id==device.Id&&s.UserId==row.UserId).ExecuteUpdateAsync(u=>u.SetProperty(s=>s.RevokedAt,Now),ct);
            }
        }
        // A previously accepted/ambiguous push must not cause a second email after logout or device removal.
        var previous=await db.NotificationDeliveries.AsNoTracking().Where(d=>d.OutboxId==row.Id&&d.Channel=="push").Select(d=>d.State).ToArrayAsync(ct);
        if(preference.EmailFallbackEnabled&&!previous.Any(s=>s is "sent" or "preview" or "uncertain" or "attempting" or "retry"))
            states.Add(await Deliver(row,"email","account",()=>transport.Email(recipient,row.Id,ct),ct));
        var deliveries=await db.NotificationDeliveries.AsNoTracking().Where(d=>d.OutboxId==row.Id).ToArrayAsync(ct);
        var state=deliveries.Any(d=>d.State=="retry"&&d.Attempts<3)?"pending":deliveries.Any(d=>d.State=="sent")?"sent":
            deliveries.Any(d=>d.State=="preview")?"preview":deliveries.Any(d=>d.State is "uncertain" or "attempting")?"uncertain":deliveries.Any(d=>d.State is "failed" or "gone" or "retry")?"failed":"suppressed";
        await Finish(row,state,ct);return true;
    }
    private async Task<string> Deliver(PortalNotificationOutbox row,string channel,string target,Func<Task<NotificationSendResult>> send,CancellationToken ct){
        var delivery=await db.NotificationDeliveries.AsNoTracking().SingleOrDefaultAsync(d=>d.OutboxId==row.Id&&d.Channel==channel&&d.TargetKey==target,ct);
        if(delivery?.State=="attempting"){
            await db.NotificationDeliveries.Where(d=>d.Id==delivery.Id).ExecuteUpdateAsync(u=>u.SetProperty(d=>d.State,"uncertain").SetProperty(d=>d.ErrorCode,"worker_interrupted").SetProperty(d=>d.UpdatedAt,Now),ct);return "uncertain";
        }
        if(delivery!=null&&delivery.State is not("pending" or "retry"))return delivery.State;
        if(delivery?.Attempts>=3){await db.NotificationDeliveries.Where(d=>d.Id==delivery.Id).ExecuteUpdateAsync(u=>u.SetProperty(d=>d.State,"failed").SetProperty(d=>d.ErrorCode,"retry_limit"),ct);return "failed";}
        var preference=await db.NotificationPreferences.AsNoTracking().SingleOrDefaultAsync(p=>p.UserId==row.UserId,ct);
        if(row.ExpiresAt<=Now||!await Eligible(row.UserId,preference,row.SchoolDate,ct)||(channel=="push"?!preference!.PushEnabled:!preference!.EmailFallbackEnabled))return "suppressed";
        if(!await db.NotificationOutbox.AnyAsync(o=>o.Id==row.Id&&o.LeaseId==row.LeaseId&&o.LeaseUntil>Now,ct))return "suppressed";
        if(delivery==null){delivery=new(){OutboxId=row.Id,Channel=channel,TargetKey=target,UpdatedAt=Now};db.NotificationDeliveries.Add(delivery);await db.SaveChangesAsync(ct);db.Entry(delivery).State=EntityState.Detached;}
        // Persist attempt intent first. A crash after provider acceptance is ambiguous, not permission to resend.
        await db.NotificationDeliveries.Where(d=>d.Id==delivery.Id).ExecuteUpdateAsync(u=>u.SetProperty(d=>d.State,"attempting").SetProperty(d=>d.Attempts,d=>d.Attempts+1).SetProperty(d=>d.UpdatedAt,Now),ct);
        var result=await send();
        await db.NotificationDeliveries.Where(d=>d.Id==delivery.Id).ExecuteUpdateAsync(u=>u.SetProperty(d=>d.State,result.State).SetProperty(d=>d.ErrorCode,result.ErrorCode).SetProperty(d=>d.UpdatedAt,Now),ct);
        return result.State;
    }
}

public sealed class PortalNotificationWorker(IServiceScopeFactory scopes,PortalNotificationOptions options,ILogger<PortalNotificationWorker> log):BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken){
        if(!options.Enabled||!options.Worker)return;
        using var timer=new PeriodicTimer(TimeSpan.FromMinutes(1));
        do{try{await using var scope=scopes.CreateAsyncScope();var worker=scope.ServiceProvider.GetRequiredService<PortalNotificationDispatcher>();
            await worker.Generate(stoppingToken);for(var i=0;i<50&&await worker.ProcessNext(stoppingToken);i++){} }
            catch(OperationCanceledException)when(stoppingToken.IsCancellationRequested){break;}
            catch(Exception){log.LogWarning("Parent alert processing needs a retry; private delivery details were not logged.");}
        }while(await timer.WaitForNextTickAsync(stoppingToken));
    }
}
