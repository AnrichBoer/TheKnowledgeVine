namespace KnowledgeVineAPI.Models.Portal;

public sealed class ParentNotificationPreference
{
    public Guid UserId {get;set;}
    public bool PushEnabled {get;set;}
    public bool EmailFallbackEnabled {get;set;}
    public DateTime EnabledAt {get;set;}
    public DateTime UpdatedAt {get;set;}
    public int Version {get;set;}=1;
}
public sealed class PortalPushSubscription
{
    public Guid Id {get;set;}=Guid.NewGuid();
    public Guid UserId {get;set;}
    public string EndpointHash {get;set;}="";
    public string ProtectedSubscription {get;set;}="";
    public string KeyId {get;set;}="";
    public DateTime CreatedAt {get;set;}
    public DateTime? RevokedAt {get;set;}
}
public sealed class PortalNotificationOutbox
{
    public Guid Id {get;set;}=Guid.NewGuid();
    public Guid UserId {get;set;}
    public DateOnly SchoolDate {get;set;}
    public string State {get;set;}="pending";
    public DateTime CreatedAt {get;set;}
    public DateTime NextAttemptAt {get;set;}
    public DateTime ExpiresAt {get;set;}
    public Guid? LeaseId {get;set;}
    public DateTime? LeaseUntil {get;set;}
    public DateTime? FinishedAt {get;set;}
}
public sealed class PortalNotificationDelivery
{
    public Guid Id {get;set;}=Guid.NewGuid();
    public Guid OutboxId {get;set;}
    public string Channel {get;set;}="";
    public string TargetKey {get;set;}="";
    public string State {get;set;}="pending";
    public int Attempts {get;set;}
    public DateTime UpdatedAt {get;set;}
    public string ErrorCode {get;set;}="";
}
