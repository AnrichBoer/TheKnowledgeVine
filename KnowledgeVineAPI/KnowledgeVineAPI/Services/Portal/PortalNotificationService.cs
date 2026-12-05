using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using KnowledgeVineAPI.Data;
using KnowledgeVineAPI.Models.Portal;
using KnowledgeVineAPI.Services.Mail;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;

namespace KnowledgeVineAPI.Services.Portal;

public sealed record NotificationPreferenceRequest([Required]bool? PushEnabled,[Required]bool? EmailFallbackEnabled,[Required,Range(0,int.MaxValue)]int? ExpectedVersion);
public sealed record PushKeys([Required,StringLength(120)]string P256dh,[Required,StringLength(40)]string Auth);
public sealed record PushRegistration([Required,StringLength(4096)]string Endpoint,[Required]PushKeys Keys);
public sealed record NotificationHistory(DateOnly SchoolDate,string State,DateTime? FinishedAt);
public sealed record ParentNotificationSettings(bool Enabled,string Mode,bool SendingEnabled,bool PushConfigured,bool EmailConfigured,
    string PublicKey,string KeyId,bool PushEnabled,bool EmailFallbackEnabled,int Version,int ActiveDevices,bool CurrentDeviceRegistered,NotificationHistory[] Recent);
public sealed class PortalNotificationException(int status,string message):Exception(message){public int Status {get;}=status;}

public static class PortalPushValidation
{
    public static byte[] Decode(string value)=>WebEncoders.Base64UrlDecode(value);
    public static bool EndpointAllowed(string endpoint){
        if(endpoint.Length>4096||!Uri.TryCreate(endpoint,UriKind.Absolute,out var uri)||uri.Scheme!="https"||uri.Port!=443||uri.UserInfo!=""||uri.Fragment!=""||uri.AbsolutePath=="/")return false;
        var host=uri.IdnHost.ToLowerInvariant();
        return host=="fcm.googleapis.com"||host=="web.push.apple.com"||host.EndsWith(".push.apple.com",StringComparison.Ordinal)
            ||host=="updates.push.services.mozilla.com"||host.EndsWith(".notify.windows.com",StringComparison.Ordinal);
    }
    public static void Validate(PushRegistration input){
        try {
            if(input.Endpoint==null||input.Keys?.P256dh==null||input.Keys.Auth==null||!EndpointAllowed(input.Endpoint))throw new FormatException();
            var key=Decode(input.Keys.P256dh);if(key.Length!=65||key[0]!=4||Decode(input.Keys.Auth).Length!=16)throw new FormatException();
            using var ec=ECDiffieHellman.Create(new ECParameters{Curve=ECCurve.NamedCurves.nistP256,Q=new(){X=key[1..33],Y=key[33..65]}});
        }catch(Exception e)when(e is FormatException or ArgumentException or CryptographicException){throw new PortalNotificationException(400,"This browser’s push subscription is not supported. Try a supported browser or use email fallback.");}
    }
}

public sealed class PortalNotificationService(PortalDbContext db,PortalNotificationOptions options,IDataProtectionProvider protection,
    IEmailTransport email,TimeProvider clock)
{
    public static readonly string DeviceCookie="KnowledgeVine.PushDevice";
    private IDataProtector Protector=>protection.CreateProtector("KnowledgeVine.PushSubscriptions.v1");
    public string ProtectDevice(Guid id)=>protection.CreateProtector("KnowledgeVine.PushDevice.v1").Protect(id.ToString());
    public Guid? ReadDevice(string? value){
        if(string.IsNullOrEmpty(value))return null;
        try{return Guid.TryParse(protection.CreateProtector("KnowledgeVine.PushDevice.v1").Unprotect(value),out var id)?id:null;}catch(CryptographicException){return null;}
    }
    public async Task RevokeOtherDeviceOwner(Guid actor,Guid? device,CancellationToken ct){
        if(device.HasValue)await db.PushSubscriptions.Where(s=>s.Id==device.Value&&s.UserId!=actor&&s.RevokedAt==null).ExecuteUpdateAsync(u=>u.SetProperty(s=>s.RevokedAt,clock.GetUtcNow().UtcDateTime),ct);
    }
    internal IQueryable<PortalUser> ReadyParents()=>db.Users.Where(u=>u.IsActive&&u.EmailConfirmed&&u.PasswordHash!=null&&u.PasswordHash!=""&&
        (from ur in db.UserRoles join r in db.Roles on ur.RoleId equals r.Id where ur.UserId==u.Id&&r.Name=="Parent" select ur).Any());
    private async Task Require(Guid actor,CancellationToken ct){if(!await ReadyParents().AnyAsync(u=>u.Id==actor,ct))throw new PortalNotificationException(403,"Active parent access is required.");}
    private void Enabled(){if(!options.Enabled)throw new PortalNotificationException(503,"Parent update alerts are not enabled yet.");}
    public async Task<ParentNotificationSettings> Settings(Guid actor,Guid? device,CancellationToken ct){
        await Require(actor,ct);var preference=await db.NotificationPreferences.AsNoTracking().SingleOrDefaultAsync(p=>p.UserId==actor,ct);
        var devices=db.PushSubscriptions.AsNoTracking().Where(s=>s.UserId==actor&&s.RevokedAt==null&&s.KeyId==options.KeyId);
        var recent=await db.NotificationOutbox.AsNoTracking().Where(o=>o.UserId==actor).OrderByDescending(o=>o.SchoolDate).Take(5).Select(o=>new NotificationHistory(o.SchoolDate,o.State,o.FinishedAt)).ToArrayAsync(ct);
        return new(options.Enabled,options.Mode,options.Send,options.PushConfigured,options.Preview||email.IsAvailable,options.PublicKey,options.KeyId,
            preference?.PushEnabled??false,preference?.EmailFallbackEnabled??false,preference?.Version??0,await devices.CountAsync(ct),device.HasValue&&await devices.AnyAsync(s=>s.Id==device.Value,ct),recent);
    }
    public async Task<ParentNotificationSettings> Save(Guid actor,Guid? device,NotificationPreferenceRequest input,CancellationToken ct){
        Enabled();if(input.PushEnabled==null||input.EmailFallbackEnabled==null||input.ExpectedVersion is null or <0)throw new PortalNotificationException(400,"Check your alert preferences.");
        if(input.PushEnabled==true&&!options.PushConfigured)throw new PortalNotificationException(503,"Phone alerts are not configured yet. Email fallback is available separately.");
        if(input.EmailFallbackEnabled==true&&!options.Preview&&!email.IsAvailable)throw new PortalNotificationException(503,"Email alerts are unavailable. Your preferences were not changed.");
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        await db.Users.FromSqlInterpolated($"SELECT * FROM users WHERE id={actor} FOR UPDATE").AsNoTracking().SingleOrDefaultAsync(ct);await Require(actor,ct);
        var row=await db.NotificationPreferences.SingleOrDefaultAsync(p=>p.UserId==actor,ct);
        if((row?.Version??0)!=input.ExpectedVersion)throw new PortalNotificationException(409,"Your preferences changed. Refresh and check them before saving.");
        var now=clock.GetUtcNow().UtcDateTime;
        if(row==null){row=new(){UserId=actor,EnabledAt=now,UpdatedAt=now};db.NotificationPreferences.Add(row);}else row.Version++;
        if(!row.PushEnabled&&!row.EmailFallbackEnabled&&(input.PushEnabled.Value||input.EmailFallbackEnabled.Value))row.EnabledAt=now;
        row.PushEnabled=input.PushEnabled.Value;row.EmailFallbackEnabled=input.EmailFallbackEnabled.Value;row.UpdatedAt=now;
        if(!row.PushEnabled)await db.PushSubscriptions.Where(s=>s.UserId==actor&&s.RevokedAt==null).ExecuteUpdateAsync(u=>u.SetProperty(s=>s.RevokedAt,now),ct);
        await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return await Settings(actor,device,ct);
    }
    public async Task<Guid> Subscribe(Guid actor,PushRegistration input,CancellationToken ct){
        Enabled();if(!options.PushConfigured)throw new PortalNotificationException(503,"Phone alerts are not configured yet.");PortalPushValidation.Validate(input);
        await using var tx=await db.Database.BeginTransactionAsync(ct);await db.Users.FromSqlInterpolated($"SELECT * FROM users WHERE id={actor} FOR UPDATE").AsNoTracking().SingleOrDefaultAsync(ct);await Require(actor,ct);
        if(!await db.NotificationPreferences.AnyAsync(p=>p.UserId==actor&&p.PushEnabled,ct))throw new PortalNotificationException(400,"Enable phone alerts in your preferences first.");
        var hash=Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(input.Endpoint)));
        var row=await db.PushSubscriptions.FromSqlInterpolated($"SELECT * FROM push_subscriptions WHERE endpoint_hash={hash} FOR UPDATE").SingleOrDefaultAsync(ct);
        if((row==null||row.RevokedAt!=null||row.UserId!=actor)&&await db.PushSubscriptions.CountAsync(s=>s.UserId==actor&&s.RevokedAt==null,ct)>=5)
            throw new PortalNotificationException(400,"Up to five devices can receive alerts. Disable old devices before adding another.");
        var now=clock.GetUtcNow().UtcDateTime;
        if(row==null){row=new(){EndpointHash=hash};db.PushSubscriptions.Add(row);}
        // Knowing the endpoint and its cryptographic keys proves possession of this browser subscription.
        row.UserId=actor;row.CreatedAt=now;row.RevokedAt=null;row.KeyId=options.KeyId;
        row.ProtectedSubscription=Protector.Protect(JsonSerializer.Serialize(input));await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);return row.Id;
    }
    internal PushRegistration Unprotect(PortalPushSubscription subscription)=>JsonSerializer.Deserialize<PushRegistration>(Protector.Unprotect(subscription.ProtectedSubscription))??throw new CryptographicException();
    public async Task RevokeDevice(Guid actor,Guid? device,CancellationToken ct){if(device.HasValue)await db.PushSubscriptions.Where(s=>s.Id==device.Value&&s.UserId==actor&&s.RevokedAt==null).ExecuteUpdateAsync(u=>u.SetProperty(s=>s.RevokedAt,clock.GetUtcNow().UtcDateTime),ct);}
    public async Task DisableAll(Guid actor,CancellationToken ct){
        await using var tx=await db.Database.BeginTransactionAsync(ct);await db.Users.FromSqlInterpolated($"SELECT * FROM users WHERE id={actor} FOR UPDATE").AsNoTracking().SingleOrDefaultAsync(ct);await Require(actor,ct);
        var now=clock.GetUtcNow().UtcDateTime;await db.PushSubscriptions.Where(s=>s.UserId==actor&&s.RevokedAt==null).ExecuteUpdateAsync(u=>u.SetProperty(s=>s.RevokedAt,now),ct);
        var preference=await db.NotificationPreferences.SingleOrDefaultAsync(p=>p.UserId==actor,ct);if(preference!=null){preference.PushEnabled=false;preference.EmailFallbackEnabled=false;preference.UpdatedAt=now;preference.Version++;await db.SaveChangesAsync(ct);}await tx.CommitAsync(ct);
    }
}
