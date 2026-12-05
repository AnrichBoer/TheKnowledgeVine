using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using KnowledgeVineAPI.Services.Mail;
using Lib.Net.Http.WebPush;
using Lib.Net.Http.WebPush.Authentication;

namespace KnowledgeVineAPI.Services.Portal;

public sealed record NotificationSendResult(string State,string ErrorCode="");
public interface IPortalNotificationTransport
{
    Task<NotificationSendResult> Push(PushRegistration target,string recipient,Guid message,DateTime expires,CancellationToken ct);
    Task<NotificationSendResult> Email(string recipient,Guid message,CancellationToken ct);
}
public sealed class PortalNotificationTransport(PortalNotificationOptions options,IEmailTransport email,IHttpClientFactory clients,TimeProvider clock):IPortalNotificationTransport
{
    public const string Message="New updates from Knowledge Vine are ready. Open your school portal to take a look.";
    private NotificationSendResult? Gate(string recipient){
        if(!options.Enabled)return new("suppressed","disabled");
        if(options.Preview)return new("preview");
        if(!options.Send)return new("suppressed","sending_disabled");
        if(options.RestrictRecipients&&!options.TestRecipients.Contains(recipient,StringComparer.OrdinalIgnoreCase))return new("suppressed","test_recipient_blocked");
        return null;
    }
    public async Task<NotificationSendResult> Push(PushRegistration target,string recipient,Guid message,DateTime expires,CancellationToken ct){
        if(Gate(recipient) is {} gate)return gate;
        if(!options.PushConfigured)return new("failed","push_not_configured");
        try {
            PortalPushValidation.Validate(target);
            var seconds=(int)Math.Clamp((expires-clock.GetUtcNow().UtcDateTime).TotalSeconds,0,86400);
            if(seconds<=0)return new("suppressed","expired");
            using var http=clients.CreateClient("knowledgevine-push");
            using var vapid=new VapidAuthentication(options.PublicKey,options.PrivateKey){Subject=options.Subject};
            var client=new PushServiceClient(http){AutoRetryAfter=false,DefaultAuthentication=vapid};
            var payload=JsonSerializer.Serialize(new{notification=new{title="Knowledge Vine",body=Message,icon="/assets/icons/portal-icon-192.png",tag="knowledgevine-"+message.ToString("N"),data=new{onActionClick=new{@default=new{operation="focusLastFocusedOrOpen",url=options.PortalUrl.AbsoluteUri}}}}});
            var subscription=new PushSubscription{Endpoint=target.Endpoint,Keys=new Dictionary<string,string>{{"p256dh",target.Keys.P256dh},{"auth",target.Keys.Auth}}};
            await client.RequestPushMessageDeliveryAsync(subscription,new PushMessage(payload){TimeToLive=seconds},ct);return new("sent");
        }catch(PushServiceClientException e){return e.StatusCode is HttpStatusCode.Gone or HttpStatusCode.NotFound?new("gone","subscription_expired"):
            (int)e.StatusCode==429||(int)e.StatusCode>=500?new("retry","push_provider_retry"):new("failed","push_provider_rejected");}
        catch(PortalNotificationException){return new("failed","invalid_subscription");}
        catch(CryptographicException){return new("failed","invalid_push_keys");}
        catch(ArgumentException){return new("failed","invalid_push_keys");}
        catch(Exception e)when(e is HttpRequestException or IOException or TaskCanceledException){if(ct.IsCancellationRequested)throw;return new("uncertain","push_acceptance_unknown");}
    }
    public async Task<NotificationSendResult> Email(string recipient,Guid message,CancellationToken ct){
        if(Gate(recipient) is {} gate)return gate;
        if(!email.IsAvailable)return new("failed","email_not_configured");
        try {
            await email.SendAsync(new(recipient,"Your Knowledge Vine updates are ready",Message+"\n\n"+options.PortalUrl.AbsoluteUri+
                "\n\nManage update alerts inside the parent portal.",MessageId:message.ToString("N")+"@knowledgevinemontessori.co.za"),ct);return new("sent");
        }catch(MailKit.Net.Smtp.SmtpCommandException e){return (int)e.StatusCode is >=400 and <500?new("retry","smtp_retry"):new("failed","smtp_rejected");}
        catch(MailKit.Security.AuthenticationException){return new("failed","smtp_authentication");}
        catch(Exception e)when(e is IOException or MailKit.ProtocolException or MailKit.CommandException or TaskCanceledException){if(ct.IsCancellationRequested)throw;return new("uncertain","email_acceptance_unknown");}
    }
}
