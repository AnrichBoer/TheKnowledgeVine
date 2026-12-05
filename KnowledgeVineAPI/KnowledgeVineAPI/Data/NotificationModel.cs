using KnowledgeVineAPI.Models.Portal;
using Microsoft.EntityFrameworkCore;

namespace KnowledgeVineAPI.Data;

internal static class NotificationModel
{
    private const string States="state IN ('pending','processing','sent','preview','uncertain','failed','suppressed')";
    public static void Configure(ModelBuilder builder)
    {
        builder.Entity<ParentNotificationPreference>(b=>{
            b.ToTable("parent_notification_preferences",t=>t.HasCheckConstraint("ck_notification_preference_version","version>0 AND updated_at>=enabled_at"));b.HasKey(x=>x.UserId);
            b.HasOne<PortalUser>().WithMany().HasForeignKey(x=>x.UserId).OnDelete(DeleteBehavior.Restrict);b.Property(x=>x.Version).IsConcurrencyToken();
        });
        builder.Entity<PortalPushSubscription>(b=>{
            b.ToTable("push_subscriptions",t=>t.HasCheckConstraint("ck_push_subscription","endpoint_hash ~ '^[0-9a-f]{64}$' AND char_length(protected_subscription)>0 AND char_length(key_id)>0 AND (revoked_at IS NULL OR revoked_at>=created_at)"));
            b.HasKey(x=>x.Id);b.Property(x=>x.Id).ValueGeneratedNever();b.HasIndex(x=>x.EndpointHash).IsUnique();b.Property(x=>x.EndpointHash).HasMaxLength(64);
            b.Property(x=>x.KeyId).HasMaxLength(64);b.Property(x=>x.ProtectedSubscription).HasColumnType("text");
            b.HasOne<PortalUser>().WithMany().HasForeignKey(x=>x.UserId).OnDelete(DeleteBehavior.Restrict);b.HasIndex(x=>new{x.UserId,x.RevokedAt});
        });
        builder.Entity<PortalNotificationOutbox>(b=>{
            b.ToTable("notification_outbox",t=>{t.HasCheckConstraint("ck_notification_outbox_state",States);t.HasCheckConstraint("ck_notification_outbox_time","expires_at>created_at AND (lease_until IS NULL)=(lease_id IS NULL)");});
            b.HasKey(x=>x.Id);b.Property(x=>x.Id).ValueGeneratedNever();b.HasOne<PortalUser>().WithMany().HasForeignKey(x=>x.UserId).OnDelete(DeleteBehavior.Restrict);
            b.Property(x=>x.State).HasMaxLength(16);b.HasIndex(x=>new{x.UserId,x.SchoolDate}).IsUnique();b.HasIndex(x=>new{x.State,x.NextAttemptAt});
        });
        builder.Entity<PortalNotificationDelivery>(b=>{
            b.ToTable("notification_deliveries",t=>{t.HasCheckConstraint("ck_notification_delivery_state","state IN ('pending','attempting','sent','preview','uncertain','failed','retry','gone','suppressed')");t.HasCheckConstraint("ck_notification_delivery_attempts","attempts BETWEEN 0 AND 4 AND channel IN ('push','email')");});
            b.HasKey(x=>x.Id);b.Property(x=>x.Id).ValueGeneratedNever();b.HasOne<PortalNotificationOutbox>().WithMany().HasForeignKey(x=>x.OutboxId).OnDelete(DeleteBehavior.Restrict);
            b.Property(x=>x.Channel).HasMaxLength(8);b.Property(x=>x.State).HasMaxLength(16);b.Property(x=>x.TargetKey).HasMaxLength(40);b.Property(x=>x.ErrorCode).HasMaxLength(40);
            b.HasIndex(x=>new{x.OutboxId,x.Channel,x.TargetKey}).IsUnique();
        });
    }
}
